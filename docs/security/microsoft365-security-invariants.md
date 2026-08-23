# Secure Microsoft 365 retrieval invariants

These invariants are mandatory for the `/secure/*` path. A future implementation that cannot preserve one must fail closed rather than weaken it.

| ID | Invariant |
|---|---|
| M365-SEC-001 | Microsoft 365 source documents are never imported into Kernel Memory document storage. |
| M365-SEC-002 | Microsoft 365 source documents are never written to a Kernel Memory vector/memory database. |
| M365-SEC-003 | Every user-facing retrieval uses the authenticated requester's delegated Microsoft identity. |
| M365-SEC-004 | Application-only SharePoint access is not a substitute for delegated authorization. |
| M365-SEC-005 | Kernel Memory neither recreates nor overrides SharePoint, Entra, sensitivity-label, or Purview authorization. |
| M365-SEC-006 | Caller tags, filters, context, names, groups, or IDs never establish authorization. |
| M365-SEC-007 | Identity, token, Microsoft authorization, malformed response, timeout, and retrieval failures fail closed. |
| M365-SEC-008 | Secure retrieval never falls back to a Kernel Memory index or document store. |
| M365-SEC-009 | Retrieved content is not written to files, document/vector/pipeline storage, durable caches, logs, or telemetry. |
| M365-SEC-010 | The model never makes authorization decisions. |
| M365-SEC-011 | Citations are copied from authoritative retrieval metadata independently of model text. |
| M365-SEC-012 | Tokens, authorization headers, questions, retrieved text, full prompts, and source content are never logged. |

## Enforcement map

The secure HTTP contracts contain only `query`/`question` and `limit`; `HttpRequestIdentityProvider` requires authenticated `tid` and immutable `oid` claims. `Microsoft365RetrievalProvider` always obtains a user token and invokes only the fixed HTTPS Microsoft Graph search endpoint. It has no dependency on ingestion, `IDocumentStorage`, `IMemoryDb`, pipeline, embedding, cache, logging, or telemetry APIs. The endpoint catches failures and has no local-search dependency or fallback. Citations are projected from provider results after generation and cannot be supplied by the model.
