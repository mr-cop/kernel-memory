// Copyright (c) Microsoft. All rights reserved.

using System.Net;
using System.Net.Http.Headers;
using Microsoft.KernelMemory.DataFormats.WebPages;

namespace Microsoft.KM.Core.UnitTests.DataFormats.WebPages;

public sealed class WebScraperTest
{
    [Theory]
    [Trait("Category", "UnitTest")]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.0.1")]
    [InlineData("192.168.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("ff02::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void ItRejectsNonPublicAddresses(string value)
    {
        Assert.False(WebScraper.IsPublicAddress(IPAddress.Parse(value)));
    }

    [Theory]
    [Trait("Category", "UnitTest")]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("2606:4700:4700::1111")]
    public void ItAcceptsPublicAddresses(string value)
    {
        Assert.True(WebScraper.IsPublicAddress(IPAddress.Parse(value)));
    }

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItRejectsHttpAndLoopbackWithoutSendingARequest()
    {
        var handler = new StubHandler(_ => throw new InvalidOperationException("Request must not be sent"));
        using var target = new WebScraper(new HttpClient(handler));

        WebScraperResult http = await target.GetContentAsync("http://8.8.8.8/page");
        WebScraperResult loopback = await target.GetContentAsync("https://127.0.0.1/page");

        Assert.False(http.Success);
        Assert.False(loopback.Success);
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItRejectsRedirectsToPrivateDestinations()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Redirect)
        {
            Headers = { Location = new Uri("http://169.254.169.254/latest/meta-data/") },
        });
        using var target = new WebScraper(new HttpClient(handler));

        WebScraperResult result = await target.GetContentAsync("https://8.8.8.8/page");

        Assert.False(result.Success);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItRejectsAChunkedResponseOverTheLimit()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = CreateContent(new byte[WebScraper.MaxResponseBytes + 1], includeLength: false),
        });
        using var target = new WebScraper(new HttpClient(handler));

        WebScraperResult result = await target.GetContentAsync("https://8.8.8.8/page");

        Assert.False(result.Success);
        Assert.Equal("Web request failed", result.Error);
    }

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItDownloadsBoundedPublicHttpsContent()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = CreateContent("safe content"u8.ToArray(), includeLength: true),
        });
        using var target = new WebScraper(new HttpClient(handler));

        WebScraperResult result = await target.GetContentAsync("https://8.8.8.8/page");

        Assert.True(result.Success);
        Assert.Equal("safe content", result.Content.ToString());
    }

    private static HttpContent CreateContent(byte[] bytes, bool includeLength)
    {
        HttpContent content = includeLength ? new ByteArrayContent(bytes) : new UnknownLengthContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        return content;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.RequestCount++;
            return Task.FromResult(responseFactory(request));
        }
    }

    private sealed class UnknownLengthContent(byte[] content) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => stream.WriteAsync(content).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
