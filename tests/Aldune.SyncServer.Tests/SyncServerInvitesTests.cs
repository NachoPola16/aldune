using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aldune.Core;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Aldune.SyncServer.Tests;

/// <summary>Invitations over HTTP: the owner (admin token) makes a code, a guest redeems it and gets a space of their own.</summary>
[Collection(nameof(SyncServerCollection))]
public sealed class SyncServerInvitesTests : IDisposable
{
    private const string Admin = "the-admin-token-of-this-server-long-enough";
    private const string Legacy = "the-original-token-of-this-server-long";
    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), $"aldune-invites-{Guid.NewGuid():N}");
    private WebApplicationFactory<Program>? _factory;

    private void Start(string? admin = Admin, string? maxSpaces = null)
    {
        Environment.SetEnvironmentVariable(BrandIdentity.SyncDataDirEnvVar, _dataDir);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokensEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokenEnvVar, Legacy);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncSpacesEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncAdminTokenEnvVar, admin);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncMaxSpacesEnvVar, maxSpaces);
        _factory = new WebApplicationFactory<Program>();
    }

    private HttpClient Client(string? bearer = null)
    {
        var client = _factory!.CreateClient();
        if (bearer is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return client;
    }

    private async Task<string> NewCode(string label = "hermano")
    {
        using var admin = Client(Admin);
        using var response = await admin.PostAsJsonAsync("/admin/v1/invites", new { label });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private async Task<(HttpStatusCode Status, string? Token)> Redeem(string code)
    {
        using var guest = Client();
        using var response = await guest.PostAsJsonAsync("/invites/v1/redeem", new { code });
        var token = response.IsSuccessStatusCode ? (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString() : null;
        return (response.StatusCode, token);
    }

    public void Dispose()
    {
        _factory?.Dispose();
        Environment.SetEnvironmentVariable(BrandIdentity.SyncAdminTokenEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncMaxSpacesEnvVar, null);
        if (Directory.Exists(_dataDir)) Directory.Delete(_dataDir, recursive: true);
    }

    [Fact]
    public async Task WithoutAnAdminTokenThereAreNoInvitationRoutes()
    {
        Start(admin: null);
        using var client = Client();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/invites/v1/redeem", new { code = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/admin/v1/invites", new { })).StatusCode);
    }

    [Fact]
    public async Task OnlyTheAdminTokenCreatesInvitations()
    {
        Start();
        using var stranger = Client("not-the-admin-token");
        using var store = Client(Legacy);

        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync("/admin/v1/invites", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await store.PostAsJsonAsync("/admin/v1/invites", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync("/admin/v1/invites", new { })).StatusCode);
    }

    [Fact]
    public async Task AGuestRedeemsACodeAndGetsAnIsolatedSpace()
    {
        Start();
        var (status, token) = await Redeem(await NewCode());
        Assert.Equal(HttpStatusCode.OK, status);
        using var guest = Client(token);
        using var owner = Client(Legacy);
        var id = Guid.NewGuid();

        using var put = await guest.PutAsync($"/api/v1/objects/{id}", Json(Envelope(id)));

        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/v1/objects/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/objects/{id}")).StatusCode);
        Assert.Equal("[]", await (await owner.GetAsync("/api/v1/objects")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ACodeWorksOnceAndAWrongOneIs400()
    {
        Start();
        var code = await NewCode();

        Assert.Equal(HttpStatusCode.OK, (await Redeem(code)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Redeem(code)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Redeem("not-a-code")).Status);
    }

    [Fact]
    public async Task TheAdminTokenCannotReadAnyStore()
    {
        Start();
        using var admin = Client(Admin);

        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/v1/objects")).StatusCode);
    }

    [Fact]
    public async Task RevokingASpaceCutsItsTokenButKeepsItsFiles()
    {
        Start();
        var (_, token) = await Redeem(await NewCode());
        using var guest = Client(token);
        var id = Guid.NewGuid();
        await guest.PutAsync($"/api/v1/objects/{id}", Json(Envelope(id)));
        using var admin = Client(Admin);
        var spaces = await (await admin.GetAsync("/admin/v1/spaces")).Content.ReadFromJsonAsync<JsonElement>();
        var name = spaces[0].GetProperty("name").GetString()!;

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/v1/spaces/{name}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/v1/objects")).StatusCode);
        Assert.True(File.Exists(Path.Combine(_dataDir, "spaces", name, "objects", $"{id:N}.json")));
    }

    private async Task<string> JoinCode(string space, string label)
    {
        using var admin = Client(Admin);
        using var response = await admin.PostAsJsonAsync($"/admin/v1/spaces/{space}/invites", new { label });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    [Fact]
    public async Task PeopleWhoJoinASpaceShareItsFilesAndEachCanBeRevoked()
    {
        Start();
        var (_, ownerToken) = await Redeem(await NewCode("Familia"));
        using var admin = Client(Admin);
        var space = (await (await admin.GetAsync("/admin/v1/spaces")).Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("name").GetString()!;
        var (_, momToken) = await Redeem(await JoinCode(space, "Mamá"));
        var (_, dadToken) = await Redeem(await JoinCode(space, "Papá"));
        using var owner = Client(ownerToken);
        using var mom = Client(momToken);
        using var dad = Client(dadToken);
        var id = Guid.NewGuid();

        foreach (var member in new[] { owner, mom, dad })
        {
            var identity = await member.GetFromJsonAsync<JsonElement>("/api/v1/space");
            Assert.Equal(space, identity.GetProperty("space").GetString());
        }

        // What mom writes, dad and the owner read: it is one store.
        Assert.Equal(HttpStatusCode.NoContent, (await mom.PutAsync($"/api/v1/objects/{id}", Json(Envelope(id)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dad.GetAsync($"/api/v1/objects/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/objects/{id}")).StatusCode);

        var members = await (await admin.GetAsync($"/admin/v1/spaces/{space}/members")).Content.ReadFromJsonAsync<JsonElement>();
        var momId = members.EnumerateArray().Single(m => m.GetProperty("label").GetString() == "Mamá").GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/v1/spaces/{space}/members/{momId}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await mom.GetAsync("/api/v1/objects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await mom.GetAsync("/api/v1/space")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dad.GetAsync($"/api/v1/objects/{id}")).StatusCode);
    }

    [Fact]
    public async Task AMemberCanLeaveItsSpaceWithItsOwnTokenAndNobodyElseLosesAccess()
    {
        Start();
        var (_, ownerToken) = await Redeem(await NewCode("Familia"));
        using var admin = Client(Admin);
        var space = (await (await admin.GetAsync("/admin/v1/spaces")).Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("name").GetString()!;
        var (_, momToken) = await Redeem(await JoinCode(space, "Mamá"));
        var (_, dadToken) = await Redeem(await JoinCode(space, "Papá"));
        using var owner = Client(ownerToken);
        using var mom = Client(momToken);
        using var dad = Client(dadToken);

        Assert.Equal(HttpStatusCode.NoContent, (await mom.DeleteAsync("/api/v1/space/membership")).StatusCode);

        // Her token stops working, her entry is gone from the list, and the others and the space are untouched.
        Assert.Equal(HttpStatusCode.Unauthorized, (await mom.GetAsync("/api/v1/space")).StatusCode);
        var members = await (await admin.GetAsync($"/admin/v1/spaces/{space}/members")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.DoesNotContain(members.EnumerateArray(), m => m.GetProperty("label").GetString() == "Mamá");
        Assert.Contains(members.EnumerateArray(), m => m.GetProperty("label").GetString() == "Papá");
        Assert.Equal(HttpStatusCode.OK, (await dad.GetAsync("/api/v1/space")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/space")).StatusCode);

        // Leaving twice finds nothing, but only the token of a member can do it: not the owner token of a space, nor a store token.
        Assert.Equal(HttpStatusCode.Unauthorized, (await mom.DeleteAsync("/api/v1/space/membership")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync("/api/v1/space/membership")).StatusCode);
        using var legacy = Client(Legacy);
        Assert.Equal(HttpStatusCode.NotFound, (await legacy.DeleteAsync("/api/v1/space/membership")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/space")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await legacy.GetAsync("/api/v1/objects")).StatusCode);
        using var nobody = Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync("/api/v1/space/membership")).StatusCode);
    }

    [Fact]
    public async Task OnlyTheAdminTokenAddsPeopleToASpaceAndAnUnknownSpaceIs404()
    {
        Start();
        await Redeem(await NewCode());
        using var stranger = Client("not-the-admin-token");
        using var admin = Client(Admin);

        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync("/admin/v1/spaces/u-00000000/invites", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/admin/v1/spaces/u-00000000/members")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync("/admin/v1/spaces/u-00000000/invites", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/v1/spaces/u-00000000/members")).StatusCode);
    }

    [Fact]
    public async Task TheSpaceLimitStopsFurtherInvitations()
    {
        Start(maxSpaces: "1");

        Assert.Equal(HttpStatusCode.OK, (await Redeem(await NewCode())).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await Redeem(await NewCode())).Status);
    }

    [Fact]
    public void AnAdminTokenEqualToAStoreTokenRefusesToStart()
    {
        Start(admin: Legacy);

        Assert.ThrowsAny<Exception>(() => _factory!.CreateClient());
    }

    [Fact]
    public async Task AGuessingGuestIsThrottled()
    {
        Start();
        HttpStatusCode last = default;
        for (var i = 0; i < 15; i++) last = (await Redeem("guess-" + i)).Status;

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task TheClientLibraryCompletesTheWholeFlow()
    {
        Start();
        using var http = _factory!.CreateClient();
        var baseUrl = http.BaseAddress!.ToString();

        var invite = await SyncInviteClient.CreateAsync(http, baseUrl, Admin, "hermano");
        Assert.True(SyncInvite.TryParse(invite, out var url, out var code));
        var token = await SyncInviteClient.RedeemAsync(http, url, code);

        using var guest = Client(token);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync("/api/v1/objects")).StatusCode);
        var again = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.RedeemAsync(http, url, code));
        Assert.Equal(InviteFailure.InvalidCode, again.Failure);
        var wrongAdmin = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.CreateAsync(http, baseUrl, "nope", null));
        Assert.Equal(InviteFailure.NotAllowed, wrongAdmin.Failure);
    }

    [Fact]
    public async Task TheClientLibraryListsAndRevokesSpaces()
    {
        Start();
        using var http = _factory!.CreateClient();
        var baseUrl = http.BaseAddress!.ToString();
        Assert.Empty(await SyncInviteClient.ListSpacesAsync(http, baseUrl, Admin));
        SyncInvite.TryParse(await SyncInviteClient.CreateAsync(http, baseUrl, Admin, "hermano"), out var url, out var code);
        var token = await SyncInviteClient.RedeemAsync(http, url, code);

        var spaces = await SyncInviteClient.ListSpacesAsync(http, baseUrl, Admin);

        var space = Assert.Single(spaces);
        Assert.Equal("hermano", space.Label);
        Assert.StartsWith("u-", space.Name);
        Assert.True(space.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.True(await SyncInviteClient.RevokeSpaceAsync(http, baseUrl, Admin, space.Name));
        Assert.Empty(await SyncInviteClient.ListSpacesAsync(http, baseUrl, Admin));
        using var guest = Client(token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/v1/objects")).StatusCode);
        // Already gone: not an error, just «nothing to revoke».
        Assert.False(await SyncInviteClient.RevokeSpaceAsync(http, baseUrl, Admin, space.Name));
        var wrongAdmin = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.ListSpacesAsync(http, baseUrl, "nope"));
        Assert.Equal(InviteFailure.NotAllowed, wrongAdmin.Failure);
    }

    [Fact]
    public async Task TheClientLibraryReportsAServerWithoutInvitations()
    {
        Start(admin: null);
        using var http = _factory!.CreateClient();

        var failure = await Assert.ThrowsAsync<InviteException>(() => SyncInviteClient.RedeemAsync(http, http.BaseAddress!.ToString(), "x"));

        Assert.Equal(InviteFailure.NotSupported, failure.Failure);
    }

    private static SyncEnvelope Envelope(Guid id) => new()
    {
        NoteId = id,
        UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        DeviceId = "device",
        CipherText = Convert.ToBase64String(new byte[64]),
        Nonce = Convert.ToBase64String(new byte[12]),
        Tag = Convert.ToBase64String(new byte[16])
    };

    private static ByteArrayContent Json(SyncEnvelope envelope)
    {
        var content = new ByteArrayContent(SyncEnvelopeCodec.Serialize(envelope));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }
}
