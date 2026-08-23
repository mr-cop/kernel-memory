// Copyright (c) Microsoft. All rights reserved.

using System;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public sealed class Microsoft365RetrievalConfig
{
    public bool Enabled { get; set; }
    public string GraphEndpoint { get; set; } = "https://graph.microsoft.com/v1.0/search/query";
    public string[] Scopes { get; set; } = ["https://graph.microsoft.com/Files.Read.All"];
    public int MaxResults { get; set; } = 25;
    public int MaxQueryLength { get; set; } = 1024;
    public int MaxResponseBytes { get; set; } = 2 * 1024 * 1024;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(20);

    public void Validate()
    {
        if (!this.Enabled) { return; }
        if (!Uri.TryCreate(this.GraphEndpoint, UriKind.Absolute, out Uri? endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps
            || !string.Equals(endpoint.Host, "graph.microsoft.com", StringComparison.OrdinalIgnoreCase)
            || endpoint.AbsolutePath != "/v1.0/search/query")
        {
            throw new ArgumentException("GraphEndpoint must be the Microsoft Graph v1.0 search endpoint.");
        }
        if (this.Scopes.Length == 0 || Array.Exists(this.Scopes, scope => !scope.StartsWith("https://graph.microsoft.com/", StringComparison.Ordinal)))
        {
            throw new ArgumentException("At least one delegated Microsoft Graph scope is required.");
        }
        if (this.MaxResults is < 1 or > 100 || this.MaxQueryLength is < 1 or > 4096 || this.MaxResponseBytes is < 1024 or > 10 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(this.MaxResults));
        }
    }
}
