using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aldune.Core;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Aldune.SyncServer.Tests;

[Collection(nameof(SyncServerCollection))]
public sealed class JoinPageTests : IDisposable
{
    private const string Token = "test-token-for-the-join-page";
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"aldune-join-{Guid.NewGuid():N}");

    [Fact]
    public async Task JoinPageIsPublicAndSpaceIdentityRequiresItsToken()
    {
        Environment.SetEnvironmentVariable(BrandIdentity.SyncDataDirEnvVar, _data);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokenEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncTokensEnvVar, null);
        Environment.SetEnvironmentVariable(BrandIdentity.SyncSpacesEnvVar, $"family={Token}");
        Environment.SetEnvironmentVariable(BrandIdentity.SyncAdminTokenEnvVar, null);
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var page = await client.GetAsync("/join");
        page.EnsureSuccessStatusCode();
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-referrer", page.Headers.GetValues("Referrer-Policy").Single());
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("aldune://join", html);
        Assert.Equal("nosniff", page.Headers.GetValues("X-Content-Type-Options").Single());
        var csp = page.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'none'", csp);
        Assert.Contains("form-action 'none'", csp);
        // A fresh nonce per request, and the same one in the script tag the policy allows.
        var nonce = System.Text.RegularExpressions.Regex.Match(csp, "'nonce-([^']+)'").Groups[1].Value;
        Assert.Contains($"nonce=\"{nonce}\"", html);
        using var second = await client.GetAsync("/join");
        Assert.DoesNotContain($"'nonce-{nonce}'", second.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/space")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var identity = await client.GetFromJsonAsync<JsonElement>("/api/v1/space");
        Assert.Equal("family", identity.GetProperty("space").GetString());
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(BrandIdentity.SyncSpacesEnvVar, null);
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }
}
