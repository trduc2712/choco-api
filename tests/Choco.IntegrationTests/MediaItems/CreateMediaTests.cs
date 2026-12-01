using System.Collections.Specialized;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Web;

using Choco.Application.Abstractions.Storage;
using Choco.Domain.AuditLogs;
using Choco.Domain.MediaItems;
using Choco.Domain.Users;
using Choco.IntegrationTests.Authentication;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Choco.IntegrationTests.MediaItems;

public sealed class CreateMediaTests : IClassFixture<MediaApiFactory>, IAsyncLifetime
{
    private readonly MediaApiFactory _factory;
    private readonly HttpClient _client;
    private readonly HttpClient _storageClient = new();
    private DateTimeOffset _now;

    public CreateMediaTests(MediaApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public async ValueTask InitializeAsync()
    {
        await _factory.ResetAsync();

        _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        _factory.TimeProvider.AdjustTime(_now);
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        _storageClient.Dispose();

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task NoToken_ReturnsUnauthorized()
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/v1/media", new { contentType = "image/webp", size = 1024 }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetMediaAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ValidRequest_CreatesPendingMediaAndAnUploadUrlThatTakesTheFile()
    {
        User user = await AddUserAsync();
        using HttpRequestMessage request = CreateRequest(new { contentType = "image/webp", size = "content".Length });

        using HttpResponseMessage response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        CreatedBody body = (await response.Content.ReadFromJsonAsync<CreatedBody>(TestContext.Current.CancellationToken))!;
        Media media = (await GetMediaAsync()).Should().ContainSingle().Subject;
        body.MediaId.Should().Be(media.Id);
        response.Headers.Location.Should().Be(new Uri(_client.BaseAddress!, $"/api/v1/media/{media.Id}"));
        media.OwnerId.Should().Be(user.Id);
        media.ContentType.Should().Be("image/webp");
        media.Size.Should().Be("content".Length);
        media.Status.Should().Be(MediaStatus.Pending);
        media.UploadExpiresAt.Should().Be(_now + Media.UploadWindow);
        media.CreatedAt.Should().Be(_now);

        Uri uploadUrl = new(body.UploadUrl);
        NameValueCollection signature = HttpUtility.ParseQueryString(uploadUrl.Query);
        uploadUrl.AbsolutePath.Should().EndWith($"/{media.StorageToken}");
        signature["X-Amz-SignedHeaders"]!.Split(';').Should().Contain(["content-length", "content-type"]);
        int.Parse(signature["X-Amz-Expires"]!, CultureInfo.InvariantCulture).Should().BeInRange(540, 660);
        using HttpResponseMessage upload = await UploadAsync(uploadUrl, "content");
        upload.StatusCode.Should().Be(HttpStatusCode.OK);
        IObjectStorage storage = _factory.Services.GetRequiredService<IObjectStorage>();
        (await storage.GetInfoAsync(StorageBucket.Uploads, media.StorageToken, TestContext.Current.CancellationToken))
            .Should().Be(new StoredObject("content".Length, "image/webp"));

        AuditLogEntry entry = (await GetAuditLogEntriesAsync()).Should().ContainSingle().Subject;
        entry.ActorId.Should().Be(user.Id);
        entry.Action.Should().Be(AuditAction.MediaCreated);
        entry.TargetType.Should().Be(AuditTargetType.Media);
        entry.TargetId.Should().Be(media.Id);
        entry.AffectedUserId.Should().BeNull();
    }

    [Fact]
    public async Task OtherTypeAndTooLargeSize_ReturnsValidationProblemAndCreatesNothing()
    {
        await AddUserAsync();
        using HttpRequestMessage request = CreateRequest(new { contentType = "image/gif", size = Media.MaxSize + 1 });

        using HttpResponseMessage response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        ValidationProblemDetails problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken))!;
        problem.Errors.Keys.Should().BeEquivalentTo(["contentType", "size"]);
        problem.Extensions["code"].Should().BeOfType<JsonElement>().Which.GetString().Should().Be("Validation.Failed");
        (await GetMediaAsync()).Should().BeEmpty();
        (await GetAuditLogEntriesAsync()).Should().BeEmpty();
    }

    private static HttpRequestMessage CreateRequest(object body)
    {
        HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/media")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Create(DateTimeOffset.UtcNow));

        return request;
    }

    private async Task<HttpResponseMessage> UploadAsync(Uri url, string content)
    {
        using ByteArrayContent file = new(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/webp");

        return await _storageClient.PutAsync(url, file, TestContext.Current.CancellationToken);
    }

    private async Task<User> AddUserAsync()
    {
        User user = User.Create("identity-id", "username", "Display Name", null);
        await _factory.ExecuteDbContextAsync(dbContext =>
        {
            dbContext.Add(user);
            return dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return user;
    }

    private Task<List<Media>> GetMediaAsync()
    {
        return _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Media>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken));
    }

    private Task<List<AuditLogEntry>> GetAuditLogEntriesAsync()
    {
        return _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<AuditLogEntry>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken));
    }

    private sealed record CreatedBody(Guid MediaId, string UploadUrl);
}
