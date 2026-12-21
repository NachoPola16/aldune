using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Aldune.Core;

/// <summary>
/// Transporte contra el servidor autohosteable. El servidor solo enumera y almacena sobres cifrados;
/// no recibe la clave de sincronización.
/// </summary>
public sealed class HttpSyncTransport : ISyncTransport, ILookStore, IDisposable
{
    /// <summary>Lo que se espera a un servidor que no contesta, aquí y en WebDAV: corto para no dejar la sync
    /// colgada al salir de casa sin VPN, largo para una subida lenta.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);

    private readonly HttpClient _client;
    private readonly Uri _baseUri;

    public HttpSyncTransport(string serverUrl, string token, TimeSpan? timeout = null)
    {
        if (!System.Uri.TryCreate(serverUrl, UriKind.Absolute, out _baseUri!) ||
            (_baseUri.Scheme is not "http" and not "https"))
            throw new ArgumentException("The sync server URL must be an absolute HTTP(S) URL.", nameof(serverUrl));
        // Without the final slash a relative route would replace the last segment of a server behind a sub-path.
        if (!_baseUri.AbsolutePath.EndsWith('/'))
            _baseUri = new UriBuilder(_baseUri) { Path = _baseUri.AbsolutePath + "/" }.Uri;
        if (string.IsNullOrWhiteSpace(token)) throw new ArgumentException("A sync server token is required.", nameof(token));

        _client = new HttpClient { Timeout = timeout ?? DefaultTimeout, MaxResponseContentBufferSize = MaxResponseBytes };
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>Tope de lo que se lee de una respuesta: el servidor propio ya rechaza objetos de más de 5 MB, y un
    /// servidor ajeno (WebDAV) no puede agotar la memoria con ocho descargas a la vez.</summary>
    internal const long MaxResponseBytes = 8 * 1024 * 1024;

    /// <summary>Releases the connections of this pass: a new client is made for every pass, and left alone its sockets and TLS sessions lingered until the GC.</summary>
    public void Dispose() => _client.Dispose();

    internal TimeSpan Timeout => _client.Timeout;

    internal long MaxResponseBufferSize => _client.MaxResponseContentBufferSize;

    public IReadOnlyCollection<Guid> UnreadableIds { get; private set; } = Array.Empty<Guid>();

    public IReadOnlyList<SyncRemoteObject> ReadAll()
    {
        using var listResponse = _client.GetAsync(BuildUri("api/v1/objects")).GetAwaiter().GetResult();
        EnsureSuccess(listResponse);
        var descriptors = listResponse.Content.ReadFromJsonAsync<List<SyncObjectDescriptor>>()
            .GetAwaiter().GetResult() ?? new List<SyncObjectDescriptor>();

        var unreadable = new ConcurrentBag<Guid>();
        var objects = ParallelDownload.Run(descriptors, async descriptor =>
        {
            using var response = await _client.GetAsync(BuildUri($"api/v1/objects/{descriptor.NoteId:N}")).ConfigureAwait(false);
            EnsureSuccess(response);
            var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            try { return new SyncRemoteObject(SyncEnvelopeCodec.Deserialize(bytes), bytes); }
            catch (UnsupportedFormatException) { throw; } // newer format: stop the pass ("update Aldune"), do not mistake it for damage
            catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException)
            {
                unreadable.Add(descriptor.NoteId);
                return null;
            }
        });
        UnreadableIds = unreadable.ToArray();
        return objects;
    }

    public void Write(SyncEnvelope envelope)
    {
        using var content = new ByteArrayContent(SyncEnvelopeCodec.Serialize(envelope));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = _client.PutAsync(BuildUri($"api/v1/objects/{envelope.NoteId:N}"), content)
            .GetAwaiter().GetResult();
        // 409 is how the server refuses to replace an object written by a newer format (see its PUT handler).
        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            throw new UnsupportedFormatException(response.Content.ReadAsStringAsync().GetAwaiter().GetResult() is { Length: > 0 } message
                ? message
                : SyncCompatibility.UnsupportedFormatMessage(SyncCompatibility.CurrentFormat + 1));
        EnsureSuccess(response);
    }

    /// <summary>The sealed look document of this store, or <c>null</c> if there is none (or the server does not know the route: it answers 404).</summary>
    public byte[]? ReadLook()
    {
        using var response = _client.GetAsync(BuildUri("api/v1/look")).GetAwaiter().GetResult();
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        EnsureSuccess(response);
        return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
    }

    public void WriteLook(byte[] sealedLook)
    {
        using var content = new ByteArrayContent(sealedLook);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var response = _client.PutAsync(BuildUri("api/v1/look"), content).GetAwaiter().GetResult();
        EnsureSuccess(response);
    }

    public void Delete(Guid noteId)
    {
        using var response = _client.DeleteAsync(BuildUri($"api/v1/objects/{noteId:N}"))
            .GetAwaiter().GetResult();
        EnsureSuccess(response);
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new InvalidOperationException(
                "The sync server rejected the token (401). Paste only the value after ALDUNE_SYNC_TOKEN=.");
        response.EnsureSuccessStatusCode();
    }

    private System.Uri BuildUri(string relative) => new(_baseUri, relative);

    private sealed class SyncObjectDescriptor
    {
        public Guid NoteId { get; set; }
        public bool Tombstone { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public string DeviceId { get; set; } = string.Empty;
    }
}
