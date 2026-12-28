using System.Net;
using System.Text;
using NetoRemote.Core.Players;
using Xunit;

namespace NetoRemote.Tests;

public sealed class VlcHttpClientTests
{
    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(handler(request));
        }
    }

    [Fact]
    public async Task ExecuteAction_StoppedPlayUsesPlPlay_AndValidatesLoopbackAndBasicAuth()
    {
        var stub = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("playlist.json"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"children\":[{\"name\":\"Playlist\",\"children\":[]}]}", Encoding.UTF8, "application/json") };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"state\":\"stopped\",\"time\":0,\"length\":100,\"fullscreen\":0,\"information\":{\"category\":{\"meta\":{\"title\":\"Serie S01E01\"}}}}", Encoding.UTF8, "application/json") };
        });

        using var http = new HttpClient(stub);
        var client = new VlcHttpClient(http);

        var res = await client.ExecuteActionAsync(8080, "minhasenha", "play");

        Assert.True(res.Ok);
        Assert.All(stub.Requests, r =>
        {
            Assert.Equal("127.0.0.1", r.RequestUri!.Host);
            Assert.Equal("Basic", r.Headers.Authorization!.Scheme);
        });
        Assert.Contains(stub.Requests, r => r.RequestUri!.Query.Contains("command=pl_play"));
    }

    [Fact]
    public async Task ExecuteAction_HttpErrorReturnsFailure_AndSkipIntroClampsSeconds()
    {
        var call = 0;
        var stub = new StubHttpHandler(req =>
        {
            call++;
            if (req.RequestUri!.AbsolutePath.EndsWith("playlist.json"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"children\":[]}", Encoding.UTF8, "application/json") };
            if (req.RequestUri.Query.Contains("command=seek"))
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"state\":\"playing\",\"time\":10,\"length\":100,\"fullscreen\":false}", Encoding.UTF8, "application/json") };
        });

        using var http = new HttpClient(stub);
        var client = new VlcHttpClient(http);

        var res = await client.ExecuteActionAsync(8080, "senha", "skip_intro", skipIntroSeconds: 999);

        Assert.False(res.Ok);
        Assert.Contains(stub.Requests, r => r.RequestUri!.Query.Contains("val=%2B300"));
    }
}
