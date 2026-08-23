// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Microsoft365Retrieval.FunctionalTests;

public sealed class SecurityTrimmingTests
{
    [Fact, Trait("Category", "FunctionalTest")]
    public async Task MicrosoftSecurityTrimsBeforeKernelMemoryReceivesContentAsync()
    {
        string baseUrl = Required("KM_M365_FUNCTIONAL_BASE_URL");
        string standardToken = Required("KM_M365_STANDARD_TOKEN");
        string financeToken = Required("KM_M365_FINANCE_TOKEN");
        string rdToken = Required("KM_M365_RD_TOKEN");
        string financeSentinel = Required("KM_M365_FINANCE_SENTINEL");
        string rdSentinel = Required("KM_M365_RD_SENTINEL");

        using var client = new HttpClient { BaseAddress = new Uri(baseUrl, UriKind.Absolute) };
        string standard = await SearchAsync(client, standardToken, "*");
        string finance = await SearchAsync(client, financeToken, "*");
        string rd = await SearchAsync(client, rdToken, rdSentinel);

        Assert.DoesNotContain(financeSentinel, standard, StringComparison.Ordinal);
        Assert.DoesNotContain(rdSentinel, standard, StringComparison.Ordinal);
        Assert.DoesNotContain(rdSentinel, finance, StringComparison.Ordinal);
        Assert.Contains(rdSentinel, rd, StringComparison.Ordinal);
    }

    private static async Task<string> SearchAsync(HttpClient client, string token, string query)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/secure/search");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(JsonSerializer.Serialize(new { query, limit = 25 }), Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private static string Required(string name) => Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException($"Functional test configuration {name} is required; see extensions/Microsoft365Retrieval/README.md.");
}
