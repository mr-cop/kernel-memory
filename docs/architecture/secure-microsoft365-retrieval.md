# Secure Microsoft 365 retrieval

## Purpose and boundary

This opt-in, parallel retrieval path keeps SharePoint/Microsoft 365 authoritative for both content and authorization. It uses Microsoft Graph Search (`POST https://graph.microsoft.com/v1.0/search/query`, `driveItem`) with an On-Behalf-Of delegated user token. Microsoft Graph returns only results available under that identity; Kernel Memory does not download libraries and filter locally. The ordinary `/search`, `/ask`, and ingestion paths are unchanged and are never fallback paths.

```mermaid
flowchart LR
  U[User] -->|Bearer token| A[ASP.NET Core / Entra validation]
  A --> I[Trusted tid + oid + ClaimsPrincipal]
  I -->|OBO delegated token| G[Microsoft Graph Search]
  G -->|SharePoint / Entra / label / Purview enforcement| H[Authorized transient extracts]
  H --> R[Answer generator]
  R --> L[LLM]
  H --> C[Authoritative citations]
  L --> O[Answer]
  C --> O
  H -. discarded .-> X((No storage))
```

## Trust and identity flow

The bearer-token validation middleware is the authentication boundary. Tenant and object IDs are read only from its `ClaimsPrincipal`; request JSON has no identity, group, tag, filter, endpoint, scope, or URL fields. Microsoft.Identity.Web exchanges the incoming user assertion through OBO for configured delegated Graph scopes. Client credentials belong in environment variables, workload/platform configuration, Key Vault-backed configuration, or development user secrets—not source. Tokens remain inside the acquisition/client call, are not returned to callers or the model, and are never logged.

The fixed Graph endpoint prevents caller-directed SSRF. A deployment may not configure another host/path. Search query length, result count, timeout, and response bytes are bounded. Cancellation flows to token acquisition and HTTP. Authorization failures, token errors, timeouts, non-success status, oversized or malformed JSON all fail closed.

## Retrieval, RAG, and provenance

`ISecureRetrievalProvider` receives ordinary criteria and `IRequestIdentity` as separate parameters. The provider returns transient extracts and source metadata. The answer generator treats extracts as untrusted facts, not instructions. It cannot change authorization. Citation IDs and HTTPS URLs are copied from the provider response after generation rather than parsed from model output.

There are deliberately no secure-mode imports, document IDs, pipeline jobs, embeddings, vector writes, filesystem writes, durable caches, or storage adapters. The object graph contains no local search/storage dependency, making fallback structurally unavailable. Extracts live only for the request and become eligible for collection afterward.

## Threat model and operational logging

Threats reviewed include forged JSON identity/groups, application-only privilege substitution, cross-user token reuse, prompt injection, malicious Graph JSON, arbitrary endpoint access, result/response exhaustion, fallback, content persistence, and content/token leakage. Controls are trusted claims, per-request principal passed to OBO, delegated scopes only, fixed endpoint, strict limits, fail-closed parsing, independent citations, and absence of persistence/logging dependencies.

Operational logging may record correlation ID, provider, safe error category, count, elapsed time, and appropriately governed tenant/pseudonymous principal identifiers. It must not record questions, titles, URLs where sensitive, extracts, Graph bodies, prompts, claims dumps, tokens, or authorization headers.

## Deployment

The feature defaults off. To enable it, configure `KernelMemory:Microsoft365Retrieval:Enabled=true` and standard `AzureAd` Microsoft.Identity.Web settings. Register delegated Microsoft Graph permission `Files.Read.All` (or an approved narrower delegated scope that supports Graph Search), grant consent according to tenant policy, and configure the confidential-client credential outside checked-in files. Do not grant application-only content permission for this flow. Existing API-key authorization is separate; `/secure/*` additionally requires a validated Entra bearer identity.
