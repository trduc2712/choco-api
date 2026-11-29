using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Choco.Domain.MediaItems;
using Choco.IntegrationTests.Feedback;
using Choco.IntegrationTests.Notifications;

using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Choco.IntegrationTests.MediaItems;

public sealed class MediaUploadLimitApiFactory : ChocoApiFactory
{
    public const int PerDay = 2;

    public MediaUploadLimitApiFactory(PostgresFixture postgres) : base(postgres) { }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:MediaUploadsPerDay"] = PerDay.ToString(CultureInfo.InvariantCulture)
            }));
    }
}

public sealed class MediaUploadRateLimitTests : IClassFixture<MediaUploadLimitApiFactory>, IAsyncLifetime
{
    private readonly MediaUploadLimitApiFactory _factory;
    private readonly HttpClient _client;

    public MediaUploadRateLimitTests(MediaUploadLimitApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public async ValueTask InitializeAsync()
    {
        await _factory.ResetAsync();
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task StartingMoreThanTheDailyLimit_ReturnsTooManyRequestsAndCreatesNoMedia()
    {
        await NotificationTestData.AddUserAsync(_factory, "identity-id-1", "username-1");
        await StartUploadsAsync("identity-id-1", MediaUploadLimitApiFactory.PerDay);

        using HttpResponseMessage response = await StartUploadAsync("identity-id-1");

        await FeedbackRateLimitRequests.AssertTooManyRequestsAsync(response, TimeSpan.FromDays(1));
        int count = await _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Media>()
            .CountAsync(TestContext.Current.CancellationToken));
        count.Should().Be(MediaUploadLimitApiFactory.PerDay);
    }

    [Fact]
    public async Task ReachingTheDailyLimit_DoesNotLimitOtherUsers()
    {
        await NotificationTestData.AddUserAsync(_factory, "identity-id-2", "username-2");
        await NotificationTestData.AddUserAsync(_factory, "identity-id-3", "username-3");
        await StartUploadsAsync("identity-id-2", MediaUploadLimitApiFactory.PerDay + 1);

        using HttpResponseMessage response = await StartUploadAsync("identity-id-3");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ReachingTheDailyLimit_DoesNotLimitOtherEndpoints()
    {
        await NotificationTestData.AddUserAsync(_factory, "identity-id-4", "username-4");
        await StartUploadsAsync("identity-id-4", MediaUploadLimitApiFactory.PerDay + 1);
        using HttpRequestMessage request = NotificationTestData.CreateRequest(HttpMethod.Get, "/api/v1/me", "identity-id-4");

        using HttpResponseMessage response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task StartUploadsAsync(string identityId, int count)
    {
        for (int index = 0; index < count; index++)
        {
            using HttpResponseMessage response = await StartUploadAsync(identityId);
        }
    }

    private async Task<HttpResponseMessage> StartUploadAsync(string identityId)
    {
        using HttpRequestMessage request = NotificationTestData.CreateRequest(HttpMethod.Post, "/api/v1/media", identityId);
        request.Content = JsonContent.Create(new { contentType = "image/webp", size = 1024 });

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
