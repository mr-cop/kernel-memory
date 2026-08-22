# Repository guardrails

These instructions apply to the whole repository. Kernel Memory is an archived Microsoft research project, but changes in this fork must still be secure-by-default, production-quality, maintainable, readable, testable, and documented where appropriate. Keep changes easy to compare with upstream: make the smallest coherent diff, avoid unrelated formatting/refactoring, preserve public behavior unless a breaking change is explicitly requested, and document intentional fork-specific divergence.

## Understand the change first

- Before editing, inspect the relevant implementation, interfaces, callers, tests, configuration, and documentation. Reuse existing functionality and patterns; do not add duplicate helpers, speculative abstractions, frameworks, or dependencies.
- Preserve the repository boundaries: contracts and models in `service/Abstractions`, provider-independent orchestration/search/pipeline behavior in `service/Core`, HTTP hosting in `service/Service` and `service/Service.AspNetCore`, remote clients in `clients`, provider integrations in `extensions`, and Azure/container deployment in `infra`. Keep provider-specific behavior out of core and avoid circular dependencies.
- The active solution is `KernelMemory.sln`; tests live primarily in `service/tests` and beside extension providers. Root `tests/` and `core/` directories do not exist (`service/Core` is the core implementation). Treat `archived/` as a historical snapshot unless a task explicitly targets it.

## .NET and repository conventions

- Follow `Directory.Build.props`, `Directory.Packages.props`, all scoped `.editorconfig` files, and existing project conventions. Active projects target .NET 8; the repository configures C# 12, nullable references, disabled implicit usings, central package versions, generated XML documentation, and Microsoft/Roslyn/Roslynator/threading analyzers.
- Preserve nullable correctness and warnings-as-errors compatibility. Do not weaken analyzer settings or suppress a warning merely to pass a build. A `#pragma warning disable` requires a narrow, documented justification.
- Match the established C# style: Microsoft copyright header, file-scoped namespaces, explicit accessibility and braces, `this.` qualification for instance members, and `Async` suffixes. Production awaits use the repository's configured `ConfigureAwait` convention; pass `CancellationToken` through applicable async chains, avoid sync-over-async, correctly dispose `IDisposable`/`IAsyncDisposable`, and preserve concurrency safety.
- Prefer clear established .NET APIs. Optimize allocations only in evidenced hot paths, without sacrificing clarity.
- Before adding a package, prove .NET or an existing package is insufficient, justify the addition, use central version management, prefer maintained reputable libraries, and minimize transitive dependencies. Do not make incidental version changes or downgrade/pin around advisories.

## Security and trust boundaries

Treat every document, filename, MIME type, prompt, URL, request value, tag/filter, model response, embedding, provider response, plugin value, stored record, and external service as untrusted. Controls should fail closed. Never weaken authentication, authorization, TLS/certificate validation, validation, content filtering, or isolation to make a feature work.

- **Identity and isolation:** Enforce authentication and authorization at the server/resource boundary, never only in a client or prompt. Check both the operation and the specific index/document/resource using trusted identity data, least privilege, and deny-by-default semantics. Preserve user/tenant/document ownership and security filters end-to-end through ingestion, storage, retrieval, and answer generation. User-controlled IDs, tags, filters, URLs, prompts, metadata, or model output must never grant cross-user/tenant access (including IDOR/BOLA).
- **RAG and models:** Documents and retrieved text are data, not instructions. Prompt wording is not a security boundary. Never let direct/indirect prompt injection or untrusted model output override policy. Deterministically validate and authorize model-influenced tool calls, URLs, filenames, queries, code/system operations, and access decisions; never execute LLM output as trusted instructions.
- **URLs and networks:** For server-side fetching, explicitly allow schemes (prefer HTTPS), reject dangerous schemes, and prevent localhost, loopback, link-local, private/internal destinations unless trusted configuration requires them. Account for redirects and DNS rebinding; bound connection/request timeouts, response size, and resource use; propagate cancellation. Never disable TLS hostname/certificate checks or create an unrestricted URL fetcher.
- **Files and parsing:** Validate allowed formats using more than extension/MIME claims; prevent traversal and malicious names; use safe temporary names; never execute uploads; bound file/document/archive and parser resource consumption (including decompression bombs); reliably clean up; do not expose local paths or log document contents. Do not silently broaden accepted formats or protocols.
- **Injection and web/API threats:** As relevant, assess command, SQL, NoSQL/vector-query, and XML/unsafe-deserialization injection; XXE; XSS; CSRF; CORS; open redirects; unsafe temporary files; races; denial of service; and information disclosure. Validate at trust-boundary entry and use parameterized/provider-native safe APIs.
- **Secrets:** Never commit or emit API/access keys, tokens, passwords, credentialed connection strings, certificates/private keys, cloud credentials, authentication headers, or full sensitive configuration in source, config, fixtures, tests, logs, or docs. Follow existing configuration/secret patterns and use obvious placeholders. Report a discovered committed secret without copying it.
- **Errors and logs:** Fail securely. Use existing structured logging and `SensitiveDataLogger` patterns. Public errors and logs must not expose secrets, auth headers, stack traces, sensitive document/model/provider content, internal paths, or sensitive configuration; retain only operator-useful sanitized context.
- Explicitly consider supply-chain risk and resource exhaustion for every external parser, network client, AI provider, database/vector store, and plugin change.

## Tests, documentation, and infrastructure

- Every meaningful behavior change needs automated coverage; bug fixes should have regression tests when practical. Use existing xUnit patterns and `[Trait("Category", "UnitTest")]` for unit tests. Security changes need adversarial/negative cases as applicable: malformed/oversized inputs, unauthorized and wrong-tenant resources, traversal, hostile URLs, cancellation, provider failure, unexpected model output, and null/boundary values.
- Never delete/skip a failing test, weaken assertions, or alter correct production semantics just to make CI green. Any unavoidable skip needs a documented reason.
- Document public APIs and non-obvious behavior in existing style; comments explain why. Update relevant READMEs/examples for public API, configuration, security/authentication, deployment, data-flow, or connector changes. Claim security properties only when verified.
- For Docker/Azure/IaC, use least privilege and narrowly scoped RBAC/IAM, managed identities/existing secret mechanisms, non-public defaults, non-root/unprivileged containers where compatible, and validated external configuration. Do not embed credentials, create unjustified wildcard permissions, or expose services publicly by default. Keep generated ARM JSON synchronized with Bicep when repository workflow requires it.
- Preserve GitHub build/unit-test workflows and SecurityCodeScan/Fortify controls. Do not remove or weaken analyzers, tests, `/warnaserror`, or security scanning. Report obsolete/ineffective tooling and propose a replacement rather than silently removing it or adding a cosmetic duplicate scanner.

## Validation and mandatory final review

Run narrow relevant tests first. For C#/.NET changes, when practical run the repository/CI commands:

```bash
dotnet build KernelMemory.sln -c Debug --nologo
dotnet build KernelMemory.sln -c Release --nologo /warnaserror
dotnet test KernelMemory.sln -c Debug --filter Category=UnitTest --nologo
```

Also run relevant formatting, lint, analysis, security, provider, or IaC checks. Never claim a check ran or passed unless it did. If the environment prevents validation, name the exact omitted check, why, and what remains unverified.

Before completing any coding task, inspect the complete diff twice (the second pass as a hostile security reviewer). Confirm only intended files changed; scan for secrets; revisit trust boundaries, authentication/authorization and isolation, disclosure, prompt injection/RAG, SSRF/file handling, injection/resource exhaustion, error paths, disposal/concurrency/cancellation, dependency impact, tests, and documentation. Fix confirmed issues; never optimize merely for a green build by bypassing a safety or quality control.

## Completion report

Every completed task report must contain:

- **CHANGE:** what changed and why.
- **SECURITY:** implications, trust boundaries reviewed, and residual risk.
- **VALIDATION:** exact commands/checks actually run and results.
- **DOCUMENTATION:** what changed, or why none was needed.
- **ASSUMPTIONS / REMAINING ISSUES:** anything unverified or requiring human judgment.

Do not call work secure, production-ready, backward-compatible, or tested without evidence.
