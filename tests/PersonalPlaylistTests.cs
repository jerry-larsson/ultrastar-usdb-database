using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Adioke.Providers.Usdb;
using Adistar.Catalog;
using Xunit;

namespace Adistar.Tests;

public sealed class PersonalPlaylistTests
{
    private sealed class Replies : HttpMessageHandler
    {
        public readonly Queue<HttpResponseMessage> Responses = new();
        public readonly List<string?> Conditions = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("https://usdb.aditi.se/api/catalog/playlists", request.RequestUri!.ToString());
            Conditions.Add(request.Headers.IfNoneMatch.SingleOrDefault()?.ToString());
            return Task.FromResult(Responses.Dequeue());
        }

        public void Add(params PersonalPlaylist[] lists)
        {
            var page = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { playlists = lists }) };
            page.Headers.ETag = EntityTagHeaderValue.Parse("\"v1\"");
            Responses.Enqueue(page);
        }
    }

    [Fact]
    public async Task PrivateListsRevalidateRetainOrderAndStayIsolatedByCredential()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            var replies = new Replies();
            replies.Add(new PersonalPlaylist("singstar", "Party", ["2", "1", "2"]));
            using var source = new UsdbClient("key-a", replies);
            var first = new PersonalPlaylists(path.FullName, "key-a", source);
            var initial = await first.Read(true, default);
            Assert.Equal(new[] { "2", "1", "2" }, initial.playlists.Single().songIds);
            var restarted = new PersonalPlaylists(path.FullName, "key-a", source);
            Assert.Equal("Party", (await restarted.Read(false, default)).playlists.Single().name);
            var another = new PersonalPlaylists(path.FullName, "key-b", source);
            Assert.Empty((await another.Read(false, default)).playlists);
            replies.Responses.Enqueue(new(HttpStatusCode.NotModified));
            Assert.Equal("Party", (await restarted.Read(true, default)).playlists.Single().name);
            Assert.Equal(new string?[] { null, "\"v1\"" }, replies.Conditions);
            replies.Responses.Enqueue(new(HttpStatusCode.ServiceUnavailable));
            var unavailable = await restarted.Read(true, default);
            Assert.NotNull(unavailable.warning);
            Assert.Single(unavailable.playlists);
            replies.Responses.Enqueue(new(HttpStatusCode.Unauthorized));
            Assert.Empty((await restarted.Read(true, default)).playlists);
            Assert.Empty((await first.Read(false, default)).playlists);
        }
        finally { path.Delete(true); }
    }

    private sealed class PublicReplies : HttpMessageHandler
    {
        internal readonly Queue<(string Path, string? ETag, HttpResponseMessage Reply)> Steps = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var step = Steps.Dequeue();
            Assert.Equal("/api/catalog/playlists/global" + step.Path, request.RequestUri!.PathAndQuery);
            Assert.Equal(step.ETag, request.Headers.IfNoneMatch.SingleOrDefault()?.ToString());
            Assert.Equal("fixture", request.Headers.GetValues("X-Api-Key").Single());
            return Task.FromResult(step.Reply);
        }
    }

    [Fact]
    public async Task GlobalSummariesAndDetailsAreSeparateAndConditional()
    {
        const string id = "215e336033cb4375a7892d30a9eb23d3";
        const string tag = "\"rev\"";
        var replies = new PublicReplies();
        var page = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
            playlists = new[] { new { id, name = "Party", revision = "r1", songCount = 3 } }, hasMore = true
        }) };
        page.Headers.ETag = EntityTagHeaderValue.Parse(tag);
        replies.Steps.Enqueue(("?offset=50&limit=50", null, page));
        replies.Steps.Enqueue(("?offset=50&limit=50", tag, new(HttpStatusCode.NotModified)));
        replies.Steps.Enqueue(("/" + id, null, new(HttpStatusCode.OK) { Content = JsonContent.Create(
            new { id, name = "Party", songIds = new[] { "4", "2", "4" } }) }));
        replies.Steps.Enqueue(("/" + id, tag, new(HttpStatusCode.NotFound)));
        using var source = new UsdbClient("fixture", replies);
        async Task<JsonElement> Query(string? list, string? etag) =>
            JsonSerializer.SerializeToElement(await source.GlobalPlaylists(list, 50, etag, default));
        var index = await Query(null, null);
        Assert.True(index.GetProperty("hasMore").GetBoolean());
        Assert.False(index.GetProperty("playlists")[0].TryGetProperty("songIds", out _));
        Assert.Equal("current", (await Query(null, index.GetProperty("etag").GetString())).GetProperty("state").GetString());
        var detail = (await Query(id, null)).GetProperty("playlist");
        Assert.Equal(new[] { "4", "2", "4" }, detail.GetProperty("songIds").Deserialize<string[]>());
        Assert.Equal("removed", (await Query(id, tag)).GetProperty("state").GetString());
        Assert.Empty(replies.Steps);
    }

    [Fact]
    public async Task SharedServiceCannotReadPersonalLists()
    {
        var path = Directory.CreateTempSubdirectory();
        try
        {
            using var service = new SongCatalog(path.FullName, path.FullName, preferredProvider: "database",
                credentialLookup: p => p == "ULTRASTAR_DATABASE" ? ("Fixture", "test-server-key") : null);
            using var result = JsonDocument.Parse(await service.Execute("accountPlaylists", """{"refresh":true}""", default));
            Assert.Equal(0, result.RootElement.GetProperty("data").GetProperty("playlists").GetArrayLength());
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); path.Delete(true); }
    }
}
