using System.Net;
using System.Text;
using Adioke.Providers.Usdb;
using Xunit;

public sealed class UsdbClientTests
{
    private sealed class Responses(Func<HttpRequestMessage,HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("https://usdb.aditi.se", request.RequestUri!.GetLeftPart(UriPartial.Authority));
            Assert.Equal("fixture", Assert.Single(request.Headers.GetValues("X-Api-Key")));
            Assert.DoesNotContain("fixture", request.RequestUri.AbsoluteUri);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task KeyAuthenticatesCatalogPageAndChart()
    {
        var requestCount = 0;
        using var client = new UsdbClient("fixture", new Responses(req =>
        {
            if (requestCount++ == 0)
            {
                Assert.Equal("/api/catalog/songs?offset=100&limit=100&revision=v1", req.RequestUri!.PathAndQuery);
                return Json("""{"songs":[{"id":"12","artist":"Åsa"}],"revision":"v1","totalCount":101}""");
            }
            Assert.Equal("/graphql", req.RequestUri!.AbsolutePath);
            Assert.Equal(HttpMethod.Post, req.Method);
            return Json("""{"data":{"song":{"document":{"rawText":"#TITLE:Test"}}}}""");
        }));
        var page = await client.SearchAsync(new(100, 100, "v1"), default);
        Assert.Equal("Åsa", Assert.Single(page.Songs).Artist);
        Assert.Equal("#TITLE:Test", await client.DownloadTextAsync("12", default));
    }

    [Fact]
    public async Task RejectedKeyProducesActionableErrorWithoutEchoingTheKey()
    {
        using var client = new UsdbClient("fixture", new Responses(_ => new(HttpStatusCode.Unauthorized)));
        var error = await Assert.ThrowsAsync<UsdbAuthenticationException>(() => client.DownloadTextAsync("12", default));
        Assert.Contains("Plugins and sources", error.Message);
        Assert.DoesNotContain("fixture", error.Message);
    }
}
