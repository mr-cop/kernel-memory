// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Mime;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.KernelMemory.Diagnostics;
using Microsoft.KernelMemory.Pipeline;

namespace Microsoft.KernelMemory.DataFormats.WebPages;

[Experimental("KMEXP00")]
public sealed class WebScraper : IWebScraper, IDisposable
{
    internal const int MaxRedirects = 5;
    internal const int MaxResponseBytes = 10 * 1024 * 1024;
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly HttpClient _httpClient;
    private readonly ILogger _log;

    public WebScraper(
        HttpClient? httpClient = null,
        ILoggerFactory? loggerFactory = null)
    {
        // The default transport resolves once, validates every returned address and connects to that
        // exact address. This avoids a validation-to-connection DNS rebinding window. A caller-supplied
        // client is privileged application configuration and is still subject to the preflight and
        // redirect checks below, but its transport is responsible for equivalent DNS pinning.
        this._httpClient = httpClient ?? CreateSecureHttpClient();
        this._httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(Telemetry.HttpUserAgent);
        this._log = (loggerFactory ?? DefaultLogger.Factory).CreateLogger<WebScraper>();
    }

    /// <inheritdoc />
    public async Task<WebScraperResult> GetContentAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return new WebScraperResult { Success = false, Error = "Invalid URL" };
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);

        try
        {
            return await this.GetAsync(uri, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new WebScraperResult { Success = false, Error = "Web request timed out" };
        }
        catch (HttpRequestException)
        {
            return new WebScraperResult { Success = false, Error = "Web request failed" };
        }
    }

    public void Dispose()
    {
        this._httpClient.Dispose();
    }

    internal static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) { address = address.MapToIPv4(); }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            byte first = address.GetAddressBytes()[0];
            return !IPAddress.IsLoopback(address)
                   && !address.IsIPv6LinkLocal
                   && !address.IsIPv6Multicast
                   && !address.IsIPv6SiteLocal
                   && first is >= 0x20 and <= 0x3f; // currently allocated global unicast 2000::/3
        }

        if (address.AddressFamily != AddressFamily.InterNetwork) { return false; }

        byte[] bytes = address.GetAddressBytes();
        return bytes[0] != 0
               && bytes[0] != 10
               && bytes[0] != 127
               && bytes[0] < 224
               && !(bytes[0] == 100 && bytes[1] is >= 64 and <= 127)
               && !(bytes[0] == 169 && bytes[1] == 254)
               && !(bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
               && !(bytes[0] == 192 && bytes[1] == 0)
               && !(bytes[0] == 192 && bytes[1] == 168)
               && !(bytes[0] == 198 && bytes[1] is 18 or 19)
               && !(bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100)
               && !(bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113);
    }

    private static HttpClient CreateSecureHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = RequestTimeout,
            PooledConnectionLifetime = TimeSpan.FromMinutes(1),
            ConnectCallback = ConnectAsync,
        };
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken).ConfigureAwait(false);
        if (addresses.Length == 0 || addresses.Any(address => !IsPublicAddress(address)))
        {
            throw new HttpRequestException("The destination is prohibited");
        }

        Exception? lastError = null;
        foreach (IPAddress address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException e)
            {
                socket.Dispose();
                lastError = e;
            }
            catch (OperationCanceledException)
            {
                socket.Dispose();
                throw;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw new HttpRequestException("Unable to connect to the destination", lastError);
    }

    private async Task<WebScraperResult> GetAsync(Uri initialUrl, CancellationToken cancellationToken)
    {
        Uri url = initialUrl;
        for (int redirects = 0; redirects <= MaxRedirects; redirects++)
        {
            if (url.Scheme != Uri.UriSchemeHttps || !await IsPublicDestinationAsync(url, cancellationToken).ConfigureAwait(false))
            {
                return new WebScraperResult { Success = false, Error = "The URL destination is prohibited" };
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using HttpResponseMessage response = await this._httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            if (IsRedirect(response.StatusCode))
            {
                if (redirects == MaxRedirects || response.Headers.Location is null)
                {
                    return new WebScraperResult { Success = false, Error = "Too many or invalid redirects" };
                }

                url = new Uri(url, response.Headers.Location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                this._log.LogError("Error while fetching web page, status code: {StatusCode}", response.StatusCode);
                return new WebScraperResult { Success = false, Error = $"HTTP error, status code: {response.StatusCode}" };
            }

            string contentType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            if (!IsAcceptedContentType(contentType))
            {
                return new WebScraperResult { Success = false, Error = "Unsupported or missing content type" };
            }

            contentType = FixContentType(contentType, url);
            await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            byte[] bytes = await ReadBoundedAsync(content, response.Content.Headers.ContentLength, cancellationToken).ConfigureAwait(false);
            return new WebScraperResult { Success = true, Content = new BinaryData(bytes), ContentType = contentType };
        }

        return new WebScraperResult { Success = false, Error = "Too many redirects" };
    }

    private static async Task<bool> IsPublicDestinationAsync(Uri url, CancellationToken cancellationToken)
    {
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(url.DnsSafeHost, cancellationToken).ConfigureAwait(false);
            return addresses.Length > 0 && addresses.All(IsPublicAddress);
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream stream, long? declaredLength, CancellationToken cancellationToken)
    {
        if (declaredLength > MaxResponseBytes) { throw new HttpRequestException("Web response is too large"); }

        await using var output = new MemoryStream(declaredLength is > 0 ? (int)declaredLength.Value : 0);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (output.Length + count > MaxResponseBytes) { throw new HttpRequestException("Web response is too large"); }
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            }

            return output.ToArray();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static bool IsRedirect(HttpStatusCode statusCode) => statusCode is
        HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod or
        HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static bool IsAcceptedContentType(string contentType) => contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || contentType.Equals(MimeTypes.Pdf, StringComparison.OrdinalIgnoreCase)
        || contentType.Equals(MimeTypes.XML, StringComparison.OrdinalIgnoreCase)
        || contentType.Equals(MimeTypes.XML2, StringComparison.OrdinalIgnoreCase);

    private static string FixContentType(string contentType, Uri url)
    {
        if (contentType.Contains(MimeTypes.PlainText, StringComparison.OrdinalIgnoreCase)
            && url.AbsolutePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) { return MimeTypes.MarkDown; }
        if (contentType.Contains(MimeTypes.MarkDownOld1, StringComparison.OrdinalIgnoreCase)
            || contentType.Contains(MimeTypes.MarkDownOld2, StringComparison.OrdinalIgnoreCase)) { return MimeTypes.MarkDown; }
        if (contentType.Contains(MimeTypes.XML2, StringComparison.OrdinalIgnoreCase)) { return MimeTypes.XML; }
        return new ContentType(contentType).MediaType;
    }
}
