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
