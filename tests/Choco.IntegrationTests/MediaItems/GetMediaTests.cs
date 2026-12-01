using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Choco.Domain.MediaItems;
using Choco.Domain.Users;
using Choco.IntegrationTests.Authentication;

using Microsoft.AspNetCore.Mvc;

namespace Choco.IntegrationTests.MediaItems;

public sealed class GetMediaTests : IClassFixture<ChocoApiFactory>, IAsyncLifetime
{
    private readonly ChocoApiFactory _factory;
    private readonly HttpClient _client;

    public GetMediaTests(ChocoApiFactory factory)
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
    public async Task NoToken_ReturnsUnauthorized()
    {
        using HttpResponseMessage response = await _client.GetAsync(
            "/api/v1/media/00000000-0000-0000-0000-000000000001", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OwnMedia_ReturnsItsStatus()
    {
        User user = await AddUserAsync("identity-id", "username");
        Media media = await AddMediaAsync(user.Id);

        using HttpResponseMessage response = await GetAsync(media.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<MediaBody>(TestContext.Current.CancellationToken))
            .Should().Be(new MediaBody(media.Id, "pending"));
    }

    [Fact]
    public async Task OtherUsersMedia_ReturnsNotFound()
    {
        await AddUserAsync("identity-id", "username");
        User other = await AddUserAsync("identity-id-2", "username-2");
        Media media = await AddMediaAsync(other.Id);

        using HttpResponseMessage response = await GetAsync(media.Id);

        await ShouldBeNotFoundAsync(response);
    }

    [Fact]
    public async Task UnknownId_ReturnsNotFound()
    {
        await AddUserAsync("identity-id", "username");

        using HttpResponseMessage response = await GetAsync(Guid.Parse("00000000-0000-0000-0000-000000000001"));

        await ShouldBeNotFoundAsync(response);
    }

    [Fact]
    public async Task EmptyId_ReturnsValidationProblem()
    {
        await AddUserAsync("identity-id", "username");

        using HttpResponseMessage response = await GetAsync(Guid.Empty);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ValidationProblemDetails problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken))!;
        problem.Errors.Keys.Should().BeEquivalentTo(["id"]);
    }

    private static async Task ShouldBeNotFoundAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        ProblemDetails problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken))!;
        problem.Extensions["code"].Should().BeOfType<JsonElement>().Which.GetString().Should().Be("Media.NotFound");
    }

    private async Task<HttpResponseMessage> GetAsync(Guid id)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/v1/media/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Create(DateTimeOffset.UtcNow));

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<User> AddUserAsync(string identityId, string username)
    {
        User user = User.Create(identityId, username, "Display Name", null);
        await _factory.ExecuteDbContextAsync(dbContext =>
        {
            dbContext.Add(user);
            return dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return user;
    }

    private async Task<Media> AddMediaAsync(Guid ownerId)
    {
        Media media = Media.Create(ownerId, "image/webp", 1024, ChocoApiFactory.StartTime);
        await _factory.ExecuteDbContextAsync(dbContext =>
        {
            dbContext.Add(media);
            return dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return media;
    }

    private sealed record MediaBody(Guid Id, string Status);
}
