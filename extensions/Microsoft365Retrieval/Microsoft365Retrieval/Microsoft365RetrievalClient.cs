// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public sealed class Microsoft365RetrievalClient
{
    private readonly HttpClient _httpClient;
    private readonly Microsoft365RetrievalConfig _config;

    public Microsoft365RetrievalClient(HttpClient httpClient, Microsoft365RetrievalConfig config)
    {
        this._httpClient = httpClient;
        this._config = config;
    }

    internal async Task<JsonDocument> SearchAsync(string query, int limit, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, this._config.GraphEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        string body = JsonSerializer.Serialize(new { requests = new[] { new { entityTypes = new[] { "driveItem" }, query = new { queryString = query }, from = 0, size = limit } } });
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(this._config.Timeout);
        using HttpResponseMessage response = await this._httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new Microsoft365RetrievalException(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? "Microsoft 365 denied retrieval."
                : "Microsoft 365 retrieval failed.");
        }
        if (response.Content.Headers.ContentLength > this._config.MaxResponseBytes)
        {
            throw new Microsoft365RetrievalException("Microsoft 365 response exceeded the configured limit.");
        }

        await using Stream source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        await using var bounded = new MemoryStream();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            int total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), timeout.Token).ConfigureAwait(false)) > 0)
            {
                total += read;
                if (total > this._config.MaxResponseBytes) { throw new Microsoft365RetrievalException("Microsoft 365 response exceeded the configured limit."); }
                await bounded.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
            }
            bounded.Position = 0;
            return await JsonDocument.ParseAsync(bounded, cancellationToken: timeout.Token).ConfigureAwait(false);
        }
        catch (JsonException e) { throw new Microsoft365RetrievalException("Microsoft 365 returned a malformed response.", e); }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }
}
