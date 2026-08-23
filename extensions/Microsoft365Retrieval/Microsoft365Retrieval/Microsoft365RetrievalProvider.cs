// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.KernelMemory.SecureRetrieval;
using Microsoft.KernelMemory.Security;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public sealed class Microsoft365RetrievalProvider : ISecureRetrievalProvider
{
    private readonly IDelegatedMicrosoftTokenProvider _tokenProvider;
    private readonly Microsoft365RetrievalClient _client;
    private readonly Microsoft365RetrievalConfig _config;

    public Microsoft365RetrievalProvider(IDelegatedMicrosoftTokenProvider tokenProvider, Microsoft365RetrievalClient client, Microsoft365RetrievalConfig config)
    {
        this._tokenProvider = tokenProvider;
        this._client = client;
        this._config = config;
    }

    public async Task<SecureRetrievalResult> SearchAsync(SecureRetrievalRequest request, IRequestIdentity identity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(identity);
        if (!this._config.Enabled) { throw new Microsoft365RetrievalException("Microsoft 365 retrieval is disabled."); }
        if (identity.Principal.Identity?.IsAuthenticated != true) { throw new UnauthorizedAccessException("Authenticated delegated identity required."); }
        if (string.IsNullOrWhiteSpace(request.Query) || request.Query.Length > this._config.MaxQueryLength) { throw new ArgumentException("Invalid search query.", nameof(request)); }
        int limit = Math.Clamp(request.Limit, 1, this._config.MaxResults);

        string token;
        try
        {
            token = await this._tokenProvider.GetTokenAsync(identity, this._config.Scopes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new Microsoft365RetrievalException("Delegated token acquisition failed.", e);
        }
        if (string.IsNullOrWhiteSpace(token)) { throw new Microsoft365RetrievalException("Delegated token acquisition failed."); }

        using JsonDocument response = await this._client.SearchAsync(request.Query, limit, token, cancellationToken).ConfigureAwait(false);
        return Parse(response, limit);
    }

    private static SecureRetrievalResult Parse(JsonDocument document, int limit)
    {
        var hits = new List<SecureRetrievalHit>();
        try
        {
            JsonElement containers = document.RootElement.GetProperty("value")[0].GetProperty("hitsContainers");
            foreach (JsonElement container in containers.EnumerateArray())
            {
                foreach (JsonElement hit in container.GetProperty("hits").EnumerateArray())
                {
                    if (hits.Count >= limit) { return new SecureRetrievalResult(hits); }
                    JsonElement resource = hit.GetProperty("resource");
                    string text = hit.TryGetProperty("summary", out JsonElement summary) ? summary.GetString() ?? string.Empty : string.Empty;
                    string title = resource.TryGetProperty("name", out JsonElement name) ? name.GetString() ?? string.Empty : string.Empty;
                    string id = resource.GetProperty("id").GetString() ?? throw new JsonException();
                    string url = resource.GetProperty("webUrl").GetString() ?? throw new JsonException();
                    if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? source) || source.Scheme != Uri.UriSchemeHttps) { throw new JsonException(); }
                    double relevance = hit.TryGetProperty("rank", out JsonElement rank) ? rank.GetDouble() : 0;
                    hits.Add(new SecureRetrievalHit(text, title, relevance,
                        new SecureSourceReference("Microsoft365", id, source.AbsoluteUri)));
                }
            }
        }
        catch (Exception e) when (e is KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException or JsonException)
        {
            throw new Microsoft365RetrievalException("Microsoft 365 returned a malformed response.", e);
        }
        return new SecureRetrievalResult(hits);
    }
}
