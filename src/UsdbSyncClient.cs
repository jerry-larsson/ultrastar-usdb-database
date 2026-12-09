using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Adistar.Catalog;

namespace Adioke.Providers.Usdb;

internal sealed partial class UsdbClient
{
    public async Task<CatalogPackage?> Sync(string? version, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, version == null ? "api/catalog/sync" :
            "api/catalog/sync?since=" + Uri.EscapeDataString(version));
        if (version != null) request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue("\"" + version + "\""));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode == HttpStatusCode.NotModified && version != null) return null;
        Check(response);
        return await response.Content.ReadFromJsonAsync<CatalogPackage>(Json, token)
            ?? throw new InvalidDataException("The sync package is missing from the response.");
    }

    private sealed record ChartResponse(ChartBody[] Songs);

    public async Task<ChartBody[]> Charts(IReadOnlyList<ChartRequest> songs, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/catalog/charts")
        {
            Content = JsonContent.Create(new { songs })
        };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        Check(response);
        return (await response.Content.ReadFromJsonAsync<ChartResponse>(Json, token))?.Songs
            ?? throw new InvalidDataException("Ultrastar Database returned an invalid chart response.");
    }
}
