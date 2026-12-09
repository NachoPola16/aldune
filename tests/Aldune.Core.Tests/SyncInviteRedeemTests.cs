using System.Net;
using System.Text;
using Aldune.Core;

namespace Aldune.Core.Tests;

public sealed class SyncInviteRedeemTests
{
    private sealed class Reply(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    [Fact]
    public async Task ARedeemReplyWithATokenReturnsIt()
    {
        using var http = new HttpClient(new Reply(HttpStatusCode.OK, """{"token":"tok123","space":"u-abcd1234"}"""));

        Assert.Equal("tok123", await SyncInviteClient.RedeemAsync(http, "https://sync.example.com/", "code"));
    }

    [Fact]
    public async Task AdminInvitationUsesTheSpaceAuthenticatedByTheProfileToken()
    {
        using var http = new HttpClient(new SpaceInviteReplies());

        var space = await SyncInviteClient.GetRegisteredSpaceAsync(http, "https://sync.example.com/", "member");
        var text = await SyncInviteClient.CreateSpaceInviteAsync(http, "https://sync.example.com/", space, "admin", "Guest");

        Assert.True(SyncInvite.TryParse(text, out var url, out var code));
        Assert.Equal("https://sync.example.com/", url);
        Assert.Equal("invite123", code);
    }

    [Fact]
    public async Task AnInvitationToASpaceAsksForTwentyFourHoursAndAPlainOneLeavesTheServerDefault()
    {
        var bodies = new List<string>();
        using var http = new HttpClient(new Recorder(HttpStatusCode.OK, """{"code":"invite123"}""", bodies));

        await SyncInviteClient.CreateSpaceInviteAsync(http, "https://sync.example.com/", "u-abcd1234", "admin", "Guest");
        await SyncInviteClient.CreateAsync(http, "https://sync.example.com/", "admin", "Guest");

        Assert.Equal(24, System.Text.Json.JsonDocument.Parse(bodies[0]).RootElement.GetProperty("expiresInHours").GetInt32());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, System.Text.Json.JsonDocument.Parse(bodies[1]).RootElement.GetProperty("expiresInHours").ValueKind);
    }

    [Fact]
    public async Task LeavingASpaceDeletesTheMembershipWithTheOwnTokenAndTellsWhetherThereWasOne()
    {
        var calls = new List<string>();
        using (var http = new HttpClient(new Recorder(HttpStatusCode.NoContent, "", calls)))
            Assert.True(await SyncInviteClient.LeaveSpaceAsync(http, "https://sync.example.com/", "member"));
        Assert.Equal(["DELETE /api/v1/space/membership Bearer member"], calls);

        // The token is already gone (401) or was never a member's (404): nothing left to leave, not an error.
        foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.Unauthorized })
        {
            using var http = new HttpClient(new Reply(status, ""));
            Assert.False(await SyncInviteClient.LeaveSpaceAsync(http, "https://sync.example.com/", "member"));
        }

        using var broken = new HttpClient(new Reply(HttpStatusCode.InternalServerError, ""));
        var error = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.LeaveSpaceAsync(broken, "https://sync.example.com/", "member"));
        Assert.Equal(InviteFailure.Server, error.Failure);
    }

    // Answers with a fixed reply and writes down what it was asked: the body of a POST, or «METHOD path Bearer token» of the others.
    private sealed class Recorder(HttpStatusCode status, string body, List<string> seen) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            seen.Add(request.Content is { } content && request.Method == HttpMethod.Post
                ? await content.ReadAsStringAsync(cancellationToken)
                : $"{request.Method} {request.RequestUri!.AbsolutePath} Bearer {request.Headers.Authorization?.Parameter}");
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class SpaceInviteReplies : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal("/api/v1/space", request.RequestUri!.AbsolutePath);
                Assert.Equal("member", request.Headers.Authorization?.Parameter);
                return Task.FromResult(Json("""{"space":"u-abcd1234"}"""));
            }

            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/admin/v1/spaces/u-abcd1234/invites", request.RequestUri!.AbsolutePath);
            Assert.Equal("admin", request.Headers.Authorization?.Parameter);
            return Task.FromResult(Json("""{"code":"invite123"}"""));
        }

        private static HttpResponseMessage Json(string body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    [Theory]
    [InlineData("""{"token":null}""")]
    [InlineData("""{"token":""}""")]
    [InlineData("""{"space":"u-abcd1234"}""")]
    [InlineData("[]")]
    public async Task ARedeemReplyWithoutAUsableTokenIsAServerFailureNotACrash(string body)
    {
        using var http = new HttpClient(new Reply(HttpStatusCode.OK, body));

        var error = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.RedeemAsync(http, "https://sync.example.com/", "code"));

        Assert.Equal(InviteFailure.Server, error.Failure);
    }
}
