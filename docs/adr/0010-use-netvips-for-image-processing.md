# 10. Use NetVips for Image Processing

Date: 2026-11-30

## Status

Accepted

## Context

Users upload images straight to a private bucket, and nothing is published
until a background job has checked the file and encoded it again
([infra ADR 9](https://github.com/trduc2712/choco-infrastructure/blob/main/docs/adr/0009-quarantine-user-uploads.md)).
Every upload is untrusted. The job has to accept only JPEG, PNG and WebP,
read the format and dimensions before it decodes any pixel, decode only the
first frame, apply the EXIF orientation, convert to sRGB, drop all metadata
and write WebP copies at widths 320, 640 and 1080 without upscaling
([#173](https://github.com/trduc2712/choco-api/issues/173)).

The job runs inside the API process, one job at a time
([infra ADR 7](https://github.com/trduc2712/choco-infrastructure/blob/main/docs/adr/0007-run-background-jobs-from-a-postgresql-queue.md)),
on an instance with 512 MB of memory and a tenth of a CPU. Uploads may be
up to 40 megapixels; one such frame decoded whole at four bytes per pixel
takes about 160 MB. The production image is a chiseled Ubuntu image, so the
library cannot rely on system packages installed at deploy time. choco-api
has no open-source license and is built to be run at no cost.

## Considered Options

- **ImageSharp.** A fully managed .NET library. It is licensed under the Six
  Labors Split License: free for open-source software, transitive use, and
  direct use by businesses under 1 million USD in annual revenue, which
  apply for a Community license. Version 4 needs a license key at build
  time for projects that reference it directly.
  [License](https://github.com/SixLabors/ImageSharp/blob/main/LICENSE) ·
  [Pricing](https://sixlabors.com/pricing/) ·
  [Key enforcement](https://sixlabors.com/posts/security-support-and-license-enforcement/)
- **SkiaSharp.** MIT-licensed .NET bindings for Google's Skia 2D graphics
  library, with native binaries in NuGet packages. Skia decodes and draws
  images; the steps from upload to resized WebP are assembled by hand.
  [SkiaSharp](https://github.com/mono/SkiaSharp)
- **Magick.NET.** .NET bindings for ImageMagick, which reads a very wide
  range of formats. In 2026, advisories included a crafted SVG that makes it
  try to reserve hundreds of gigabytes, and a crafted image that gets past
  its configured memory cap.
  [CVE-2026-25985](https://advisories.gitlab.com/nuget/magick.net-q16-x64/CVE-2026-25985/) ·
  [CVE-2026-53460](https://advisories.gitlab.com/nuget/magick.net-q16-anycpu/CVE-2026-53460/)
- **NetVips.** MIT-licensed .NET bindings for libvips, a streaming image
  library, with prebuilt libvips binaries in NuGet packages. libvips is
  under LGPLv3 and the binaries bundle libraries under several other
  licenses. Its thumbnail operation shrinks while it decodes, applies the
  EXIF orientation, loads only the first frame by default and can refuse
  to upscale.
  [NetVips](https://github.com/kleisauke/net-vips) ·
  [Thumbnail](https://www.libvips.org/API/current/ctor.Image.thumbnail.html) ·
  [Bundled licenses](https://github.com/kleisauke/libvips-packaging/blob/main/THIRD-PARTY-NOTICES.md)

## Decision

choco-api uses NetVips with the prebuilt libvips binaries for image
processing.

- Block every libvips loader except JPEG, PNG and WebP before the job reads
  any upload, so a file in another format is refused instead of decoded.
- Read the header first, then make each variant with the thumbnail
  operation: shrink while decoding, never upscale, use the first frame only
  and convert to sRGB. Encode WebP with all metadata dropped.
- Run libvips on one thread with its operation cache turned off, to match
  the single job and keep memory low.
- Pin the NetVips and native binary versions, and upgrade them when libvips
  or a bundled library publishes a security fix.

A trial on the production base image, limited to 512 MB and a tenth of a
CPU, processed 40-megapixel JPEG, PNG and WebP files into all three
variants with a peak of 58 to 94 MB, and up to 203 MB for interlaced PNG
and progressive JPEG, the .NET runtime included. It also confirmed the
orientation, first frame, sRGB conversion, dropped metadata and the refusal
of an SVG file. ImageSharp would need a Community license and a key in
every build, which a free project without an open-source license would
have to keep applying for. SkiaSharp would leave orientation, colour
conversion and resizing to code written and tested here. Magick.NET brings
the largest set of formats to an input that only ever needs three, and its
recent advisories include getting past the memory cap this job would rely
on. Neither ImageSharp nor SkiaSharp was measured.

## Consequences

Easier:

- Most images stay far below the instance's memory, because libvips
  streams and shrinks while it decodes.
- One operation covers decoding, orientation, colour conversion and
  resizing, so little image code is written here.
- No license key or application is needed to build or run.

Harder:

- Interlaced PNG and progressive JPEG reach about 200 MB, and this has not
  been measured together with the API's own memory.
- libvips is native code inside the API process: a crash or a memory fault
  in it takes the API down, not just the job.
- The LGPLv3 and other bundled licenses require their notices to ship with
  the image.
- The native binaries add about 18 MB to the image, and local development
  needs the binaries for each developer's platform.
- Security fixes in libvips and its bundled libraries arrive only through
  new NetVips native packages, which the team has to watch for.
