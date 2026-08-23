// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.KernelMemory.Microsoft365Retrieval;
using Microsoft.KernelMemory.SecureRetrieval;
using Microsoft.KernelMemory.Security;
using Xunit;

namespace Microsoft365Retrieval.UnitTests;

public sealed class Microsoft365RetrievalProviderTests
{
    private const string Sentinel = "M365_PRIVATE_SENTINEL_91F0A7";

    [Fact, Trait("Category", "UnitTest")]
    public void IdentityRequiresAuthenticatedPrincipalAndRequestHasNoSecurityClaims()
    {
        Assert.Throws<UnauthorizedAccessException>(() => new RequestIdentity("tenant", "user", new ClaimsPrincipal()));
        string[] requestProperties = typeof(SecureRetrievalRequest).GetProperties().Select(property => property.Name).ToArray();
        Assert.Equal(["Query", "Limit"], requestProperties);
    }

    [Fact, Trait("Category", "UnitTest")]
    public async Task UsesTrustedDelegatedIdentityAndPreservesProvenanceAsync()
    {
        var tokenProvider = new TokenProvider();
        var handler = new Handler(HttpStatusCode.OK, """{"value":[{"hitsContainers":[{"hits":[{"rank":1,"summary":"M365_PRIVATE_SENTINEL_91F0A7","resource":{"id":"source-1","name":"private","webUrl":"https://contoso.sharepoint.com/doc"}}]}]}]}""");
        Microsoft365RetrievalProvider provider = CreateProvider(tokenProvider, handler);
        RequestIdentity identity = Identity("tenant-a", "user-a");

        SecureRetrievalResult result = await provider.SearchAsync(new SecureRetrievalRequest("question", 10), identity, default);

        Assert.Same(identity, tokenProvider.Identity);
        Assert.Contains(Sentinel, result.Results[0].Text, StringComparison.Ordinal);
        Assert.Equal("source-1", result.Results[0].Source.SourceId);
        Assert.Equal("https://contoso.sharepoint.com/doc", result.Results[0].Source.Url);
        Assert.Equal("Bearer delegated-token", handler.Authorization);
    }

    [Theory, Trait("Category", "UnitTest")]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task MicrosoftFailuresFailClosedAsync(HttpStatusCode status)
    {
        Microsoft365RetrievalProvider provider = CreateProvider(new TokenProvider(), new Handler(status, "error"));
        await Assert.ThrowsAsync<Microsoft365RetrievalException>(() => provider.SearchAsync(
            new SecureRetrievalRequest("question", 10), Identity("tenant", "user"), default));
    }

    [Fact, Trait("Category", "UnitTest")]
    public async Task TokenFailureFailsClosedAsync()
    {
        Microsoft365RetrievalProvider provider = CreateProvider(new TokenProvider(fail: true), new Handler(HttpStatusCode.OK, "{}"));
        await Assert.ThrowsAsync<Microsoft365RetrievalException>(() => provider.SearchAsync(
            new SecureRetrievalRequest("question", 10), Identity("tenant", "user"), default));
    }

    [Fact, Trait("Category", "UnitTest")]
    public async Task MalformedResponseFailsClosedAsync()
    {
        Microsoft365RetrievalProvider provider = CreateProvider(new TokenProvider(), new Handler(HttpStatusCode.OK, "{}"));
        await Assert.ThrowsAsync<Microsoft365RetrievalException>(() => provider.SearchAsync(
            new SecureRetrievalRequest("question", 10), Identity("tenant", "user"), default));
    }

    [Fact, Trait("Category", "UnitTest")]
    public async Task CancellationPropagatesAsync()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Microsoft365RetrievalProvider provider = CreateProvider(new TokenProvider(), new Handler(HttpStatusCode.OK, "{}"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.SearchAsync(
            new SecureRetrievalRequest("question", 10), Identity("tenant", "user"), cancellation.Token));
    }

    [Fact, Trait("Category", "UnitTest")]
    public async Task LimitsAreEnforcedAsync()
    {
        var handler = new Handler(HttpStatusCode.OK, """{"value":[{"hitsContainers":[{"hits":[]}]}]}""");
        Microsoft365RetrievalProvider provider = CreateProvider(new TokenProvider(), handler, maxResults: 2);
        await provider.SearchAsync(new SecureRetrievalRequest("question", 100), Identity("tenant", "user"), default);
        Assert.Contains("\"size\":2", handler.Body, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentException>(() => provider.SearchAsync(
            new SecureRetrievalRequest(new string('x', 1025), 1), Identity("tenant", "user"), default));
    }

    private static Microsoft365RetrievalProvider CreateProvider(TokenProvider token, Handler handler, int maxResults = 25)
    {
        var config = new Microsoft365RetrievalConfig { Enabled = true, MaxResults = maxResults };
        return new Microsoft365RetrievalProvider(token, new Microsoft365RetrievalClient(new HttpClient(handler), config), config);
    }

    private static RequestIdentity Identity(string tenant, string user) => new(tenant, user,
        new ClaimsPrincipal(new ClaimsIdentity([new Claim("tid", tenant), new Claim("oid", user)], "test")));

    private sealed class TokenProvider(bool fail = false) : IDelegatedMicrosoftTokenProvider
    {
        public IRequestIdentity? Identity { get; private set; }
        public Task<string> GetTokenAsync(IRequestIdentity identity, string[] scopes, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.Identity = identity;
            return fail ? Task.FromException<string>(new InvalidOperationException("token failed")) : Task.FromResult("delegated-token");
        }
    }

    private sealed class Handler(HttpStatusCode status, string content) : HttpMessageHandler
    {
        public string? Authorization { get; private set; }
        public string Body { get; private set; } = string.Empty;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Authorization = request.Headers.Authorization?.ToString();
            this.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
        }
    }
}
