using Choco.Domain.MediaItems;
using Choco.Domain.Users;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Choco.Infrastructure.Persistence.Configurations;

internal sealed class MediaConfiguration : IEntityTypeConfiguration<Media>
{
    public void Configure(EntityTypeBuilder<Media> builder)
    {
        builder.ToTable("media", table => table.HasComment("Images that users upload."));
        builder.HasKey(media => media.Id);
        builder.Property(media => media.Id).ValueGeneratedNever();
        builder.Property(media => media.OwnerId).HasComment("User who uploaded the image.");
        builder.Property(media => media.StorageToken)
            .HasMaxLength(Media.StorageTokenLength)
            .HasComment("Random name of the image's files in object storage.");
        builder.Property(media => media.ContentType)
            .HasMaxLength(Media.ContentTypeMaxLength)
            .HasComment("Content type the client declared, such as image/png.");
        builder.Property(media => media.Size).HasComment("Size in bytes the client declared.");
        builder.Property(media => media.Status)
            .HasConversion<string>()
            .HasMaxLength(Media.StatusMaxLength)
            .HasComment("Pending, Processing, Ready or Failed.");

        builder.HasIndex(media => media.StorageToken).IsUnique();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(media => media.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
