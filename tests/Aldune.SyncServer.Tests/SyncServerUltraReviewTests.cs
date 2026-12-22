using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Aldune.Core;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Aldune.SyncServer.Tests;

[Collection(nameof(SyncServerCollection))]
public sealed class SyncServerUltraReviewTests : IDisposable
{
    private const string Admin = "the-admin-token-of-this-server-long-enough";
    // Beside the test binaries, not in the temp folder: that one can be on another drive (it is in the CI), and there is no relative path between drives.
    private readonly string _dataDir = Path.Combine(Environment.CurrentDirectory, $"aldune-ultra-{Guid.NewGuid():N}");
    private WebApplicationFactory<Program>? _factory;

    private void Start(string? admin, string? dataDir = null)
    {
        _factory?.Dispose();
        Environment.SetEnvironmentVariable(BrandIdentity.SyncDataDirEnvVar, dataDir ?? _dataDir);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokensEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokenEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncSpacesEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncAdminTokenEnvVar, admin);
        _factory = new WebApplicationFactory<Program>();
    }

    private HttpClient Client(string? bearer = null)
    {
        var client = _factory!.CreateClient();
        if (bearer is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return client;
    }

    private async Task<string> Guest()
    {
        using var admin = Client(Admin);
        var invite = await (await admin.PostAsJsonAsync("/admin/v1/invites", new { })).Content.ReadFromJsonAsync<JsonElement>();
        using var guest = Client();
        var redeemed = await guest.PostAsJsonAsync("/invites/v1/redeem", new { code = invite.GetProperty("code").GetString() });
        return (await redeemed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    public void Dispose()
    {
        _factory?.Dispose();
        Environment.SetEnvironmentVariable(BrandIdentity.SyncAdminTokenEnvVar, null);
        if (Directory.Exists(_dataDir)) Directory.Delete(_dataDir, recursive: true);
    }

    [Fact]
    public async Task InvitedSpacesKeepWorkingWithoutTheAdminToken()
    {
        Start(Admin);
        var token = await Guest();

        Start(admin: null);
        using var guest = Client(token);
        using var anyone = Client();

        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync("/api/v1/objects")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anyone.PostAsJsonAsync("/admin/v1/invites", new { })).StatusCode);
    }

    [Fact]
    public async Task ARelativeDataDirectoryServesItsObjects()
    {
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, _dataDir);
        Assert.False(Path.IsPathRooted(relative));
        Start(Admin, relative);
        using var guest = Client(await Guest());
        var id = Guid.NewGuid();
        var envelope = new SyncEnvelope { NoteId = id, UpdatedAt = DateTimeOffset.UtcNow, DeviceId = "device", CipherText = "AAAA", Nonce = "AAAAAAAAAAAAAAAA", Tag = "AAAAAAAAAAAAAAAAAAAAAA==" };
        using var body = new ByteArrayContent(SyncEnvelopeCodec.Serialize(envelope));
        body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsync($"/api/v1/objects/{id}", body)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/v1/objects/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("::ffff:192.0.2.1", "192.0.2.1", true)]
    [InlineData("192.0.2.1", "192.0.2.2", false)]
    public void TheFailureLimitCountsAnIpv6Network(string first, string second, bool same)
    {
        var a = AuthFailureLimiter.ClientAddress(null, IPAddress.Parse(first), false);
        var b = AuthFailureLimiter.ClientAddress(null, IPAddress.Parse(second), false);

        Assert.Equal(same, a == b);
    }
}
