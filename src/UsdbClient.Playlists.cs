using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Adistar.Catalog;

namespace Adioke.Providers.Usdb;

internal sealed partial class UsdbClient
{
    public async Task<PersonalPlaylistSnapshot?> FetchPlaylists(string? etag, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/catalog/playlists");
        if (etag != null) request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(etag));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode == HttpStatusCode.NotModified && etag != null) return null;
        Check(response);
        var body = await response.Content.ReadFromJsonAsync<PersonalPlaylistEnvelope>(Json, token);
        if (body?.playlists == null || !PersonalPlaylistSnapshot.Valid(body.playlists))
            throw new InvalidDataException("Ultrastar Database returned invalid playlists.");
        return new(response.Headers.ETag?.ToString(), body.playlists);
    }
}

internal sealed record GlobalPlaylistSummary(string id, string name, string revision, int songCount);
internal sealed record GlobalPlaylistPage(GlobalPlaylistSummary[] playlists, bool hasMore);

internal sealed partial class UsdbClient
{
    public async Task<object> GlobalPlaylists(string? id, int offset, string? etag, CancellationToken token)
    {
        if (offset < 0 || (id != null && !Guid.TryParseExact(id, "N", out _)))
            throw new ArgumentException("The playlist ID or page offset is invalid.");
        var path = "api/catalog/playlists/global" + (id == null ? $"?offset={offset}&limit=50" : "/" + id);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (!string.IsNullOrEmpty(etag) && etag.Length <= 150 && EntityTagHeaderValue.TryParse(etag, out var tag)
            && tag.Tag != "*") request.Headers.IfNoneMatch.Add(tag);
        using var response = await http.SendAsync(request, token);
        if (response.StatusCode == HttpStatusCode.NotModified && request.Headers.IfNoneMatch.Count != 0)
            return new { state = "current" };
        if (id != null && response.StatusCode == HttpStatusCode.NotFound) return new { state = "removed" };
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return new { state = "auth" };
        Check(response);
        var next = response.Headers.ETag?.ToString();
        if (id != null)
        {
            var list = await response.Content.ReadFromJsonAsync<PersonalPlaylist>(Json, token);
            if (list == null || list.id != id || !PersonalPlaylistSnapshot.Valid([list]))
                throw new InvalidDataException("Ultrastar Database returned an invalid global playlist.");
            return new { state = "ok", etag = next, playlist = list };
        }
        var page = await response.Content.ReadFromJsonAsync<GlobalPlaylistPage>(Json, token);
        if (page?.playlists == null || page.playlists.Length > 50 || page.playlists.Any(list => list == null ||
            !Guid.TryParseExact(list.id, "N", out _) || string.IsNullOrWhiteSpace(list.name) || list.songCount < 0))
            throw new InvalidDataException("Ultrastar Database returned an invalid list of global playlists.");
        return new { state = "ok", etag = next, page.playlists, page.hasMore };
    }
}
