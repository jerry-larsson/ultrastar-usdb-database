using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Adistar.Catalog;

namespace Adioke.Providers.Usdb;

internal sealed partial class UsdbClient : IDatabaseSource, ISyncPackageClient
{
    private readonly HttpClient http;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record Preview(string? Audio, bool Cover);

    internal UsdbClient(string? key, HttpMessageHandler? handler = null)
    {
        http = new(handler ?? new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All
        })
        {
            BaseAddress = new Uri("https://usdb.aditi.se/"),
            Timeout = TimeSpan.FromSeconds(30),
            MaxResponseContentBufferSize = 4 * 1024 * 1024
        };
        if (!string.IsNullOrWhiteSpace(key))
        {
            if (key.Length > 512 || key.Trim().Any(c => c < 33 || c > 126))
                throw new UsdbAuthenticationException("The API key contains invalid characters.");
            http.DefaultRequestHeaders.Add("X-Api-Key", key.Trim());
        }
    }

    private static void Check(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UsdbAuthenticationException("Ultrastar Database rejected the API key. Replace it in Settings → Plugins and sources.");
        response.EnsureSuccessStatusCode();
    }

    public async Task<UsdbPage> SearchAsync(UsdbSearchParameters p, CancellationToken token)
    {
        var path = $"api/catalog/songs?offset={p.Start}&limit={p.Limit}";
        if (p.Revision != null) path += "&revision=" + Uri.EscapeDataString(p.Revision);
        using var response = await http.GetAsync(path, token);
        Check(response);
        var page = await response.Content.ReadFromJsonAsync<UsdbPage>(Json, token);
        if (page?.Songs == null || string.IsNullOrEmpty(page.Revision) || page.TotalCount < 0 ||
            page.Songs.Length != Math.Min(p.Limit, Math.Max(0, page.TotalCount - p.Start)) ||
            page.Songs.Any(s => string.IsNullOrWhiteSpace(s?.Id)) || (p.Revision != null && page.Revision != p.Revision))
            throw new InvalidDataException("Ultrastar Database returned an invalid catalog page.");
        return page;
    }

    public async Task<string> DownloadTextAsync(string songId, CancellationToken token)
    {
        const string query = "query Chart($id: String!) { song(id: $id) { document { rawText } } }";
        using var response = await http.PostAsJsonAsync("graphql", new { query, variables = new { id = songId } }, token);
        Check(response);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(token));
        var root = json.RootElement;
        if (root.TryGetProperty("errors", out _))
            throw new HttpRequestException("Ultrastar Database could not read the chart.", null, HttpStatusCode.BadGateway);
        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("song", out var song) && song.ValueKind == JsonValueKind.Object &&
            song.TryGetProperty("document", out var doc) && doc.ValueKind == JsonValueKind.Object &&
            doc.TryGetProperty("rawText", out var text) && text.ValueKind == JsonValueKind.String)
            return text.GetString()!;
        throw new FileNotFoundException("This chart is not available in Ultrastar Database yet.");
    }

    internal async Task<Edition[]> Editions(CancellationToken token)
    {
        using var response = await http.GetAsync("api/catalog/editions", token);
        Check(response);
        return await response.Content.ReadFromJsonAsync<Edition[]>(Json, token)
            ?? throw new InvalidDataException("Ultrastar Database returned an invalid playlist.");
    }

    public async Task<UsdbSample> Sample(int id, CancellationToken token)
    {
        using var response = await http.GetAsync($"api/catalog/songs/{id}/preview", token);
        Check(response);
        var preview = await response.Content.ReadFromJsonAsync<Preview>(Json, token);
        return new(UsdbSamples.AudioUrl(preview?.Audio), preview?.Cover == true);
    }

    public Uri Thumbnail(string id) => new(http.BaseAddress!, $"api/catalog/songs/{Uri.EscapeDataString(id)}/cover");

    // Only the fixed database origin may receive the user's key.
    public Task<HttpResponseMessage> FetchCover(Uri uri, CancellationToken token) =>
        http.BaseAddress!.IsBaseOf(uri) ? http.GetAsync(uri, token) : throw new ArgumentOutOfRangeException(nameof(uri));

    public void Dispose() => http.Dispose();
}

