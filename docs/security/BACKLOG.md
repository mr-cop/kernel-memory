# Kernel Memory Fork — Security Remediation Backlog

> Generated from the source-level security assessment supplied by the repository owner.
>
> This file is the authoritative remediation backlog for Codex work. `AGENTS.md` remains authoritative for repository-wide engineering rules.

## Operating model

- Never make remediation changes directly on `main`.
- Work on **one backlog item per branch/PR**, except where this file explicitly groups tightly coupled findings.
- Before changing code, independently verify the finding against the current `main`.
- If the finding is not reproducible or the root cause materially differs from this backlog, do not force a fix. Record the verification result and stop.
- Use the branch name specified by the backlog item.
- Implement the **smallest complete remediation** that closes the stated attack path.
- Add regression/adversarial tests that would have exposed the vulnerable behaviour.
- Do not weaken authentication, authorisation, TLS, validation, analyzers, CI, tests, or existing security controls to make a change pass.
- Review the final diff for bypasses and equivalent vulnerable paths.
- Do not silently fix unrelated findings. Add a note to the appropriate backlog item instead.
- Update only the current backlog item while working on it.
- Open a PR against `main`; **do not merge it**.
- After a PR is merged, the next remediation branch must be created from the updated `main`.

## Status values

- `OPEN` — not yet started
- `VERIFYING` — finding is being reproduced/traced
- `IN PROGRESS` — remediation is being implemented
- `PR OPEN` — implementation is ready for human review
- `MERGED` — PR has been merged, pending independent revalidation
- `REVALIDATED` — remediation has been independently retested
- `CLOSED` — finding is fully resolved
- `NOT REPRODUCIBLE` — assessment finding could not be confirmed
- `ACCEPTED RISK` — deliberately not remediated, with documented approval/rationale

## Priority model

- `P0` — urgent exploit or confidentiality/integrity exposure
- `P1` — substantial security boundary weakness requiring prompt remediation
- `P2` — meaningful defence-in-depth or availability issue
- `P3` — hardening / architectural improvement

---

# P0 — Immediate remediation

## SEC-001 — Filesystem containment and identifier validation

**Status:** PR OPEN

**Priority:** P0  
**Severity:** Critical  
**Confidence:** High  
**Branch:** `security/SEC-001-filesystem-containment`  
**Dependencies:** None  
**Source assessment:** A1

### Security objective

No untrusted index, document, filename, volume, or storage identifier may cause a filesystem operation outside the configured storage root.

### Confirmed attack paths

- Caller-controlled `documentId` can reach storage without `Document.ValidateId`.
- Caller-controlled `index` can include `.` / `..`.
- `DiskFileSystem.ValidatePath` permits forward slashes and dot traversal components.
- `Path.Join` is used without canonical containment verification.
- Read, write, existence and recursive-delete operations can therefore escape the intended storage tree.

### Required remediation

1. Introduce/reuse one canonical validator for index and document identifiers.
2. Apply it at every external boundary and all relevant internal storage entry points.
3. Reject:
   - `.` and `..`
   - path separators
   - rooted/absolute paths
   - control/NUL characters
   - invalid Unicode/path separator variants
   - identifiers outside an explicit length/character allowlist
4. Independently harden `DiskFileSystem`:
   - canonicalise root and candidate using `Path.GetFullPath`;
   - require separator-aware containment beneath the expected root;
   - apply the containment check to read, write, existence and deletion;
   - defend against symlink/junction escape where the platform permits.
5. Do not reveal resolved storage paths in public errors/logs.

### Acceptance criteria

- Traversal cannot escape the configured storage root even if an upstream validator is bypassed.
- Valid historical identifiers continue to work where compatible with the allowlist.
- Recursive delete cannot target the storage parent or sibling directories.
- Storage-level containment provides defence in depth independently of HTTP validation.

### Required tests

- IDs: `.`, `..`, `../x`, `a/../../x`.
- Unix and Windows absolute/rooted paths.
- `/`, `\`, encoded/mixed separators and Unicode separator variants.
- NUL/control characters.
- overlong IDs.
- positive IDs containing ordinary `.` characters where currently supported.
- sentinel-file tests for upload/download/status/delete-document/delete-index.
- symlink/junction escape tests where supported.

### Completion record

- [x] Vulnerability reproduced/traced
- [x] Root cause confirmed
- [x] HTTP/input validation fixed
- [x] Storage containment fixed
- [x] Regression/adversarial tests added
- [ ] Relevant build/tests/analyzers pass (the environment does not contain the `dotnet` executable)
- [x] Bypass review completed
- [x] Equivalent paths reviewed
- [ ] PR opened (GitHub remote and PR tooling are unavailable; branch is ready for the Create PR workflow)
- [ ] PR merged
- [ ] Revalidated against updated `main`

**PR:** Prepared from `security/SEC-001-filesystem-containment`; GitHub remote/PR tooling unavailable in this environment.
**Commit(s):** The SEC-001 remediation commit on `security/SEC-001-filesystem-containment`.
**Verification notes:** Confirmed on commit `9446c4f`: `MemoryService`/`MemoryServerless` cleaned index names without validating them and passed several caller-supplied document IDs directly to orchestration. `IndexName.CleanName` only trimmed input. `SimpleFileStorage` forwarded index/document identifiers to `DiskFileSystem`, whose volume validator accepted `.` and `..`, whose relative-path validator accepted dot traversal and `/`, and whose `Path.Join` calls did not canonicalize or verify containment. Consequently deletion with volume `..` resolved to the configured storage root's parent, while document paths such as `../../x` reached siblings for read/write/existence/deletion. The remediation applies the canonical ASCII identifier allowlist at public/core and document-storage boundaries, rejects traversal/rooted/control/Unicode-separator inputs, canonicalizes every disk candidate, enforces separator-aware root containment, and rejects existing symlink/reparse-point components. Tests cover traversal across read/write/existence/file-delete/directory-delete/volume-delete, absolute/mixed/Unicode/control/overlong identifiers, ordinary dots, sentinel preservation, and symlink escape. Equivalent `IFileSystem` call sites and filesystem-backed document/vector/queue paths were reviewed; unrelated provider-specific authorization and SSRF findings were not changed. `git diff --check` passed; .NET builds/tests could not run because `dotnet` is not installed.
**Residual risk:** Reparse-point checks are best-effort and cannot eliminate a privileged local attacker's time-of-check/time-of-use replacement race; the storage root and its parent must remain non-writable by untrusted principals. Historical non-ASCII identifiers and identifiers longer than 128 characters are intentionally rejected by the explicit cross-provider allowlist and may require operator-led migration. Cloud/object storage implementations do not provide host-filesystem traversal, but must retain their own key validation and authorization.

---

## SEC-002 — Fail closed when HTTP authentication is disabled

**Status:** PR OPEN
**Priority:** P0  
**Severity:** High  
**Confidence:** High  
**Branch:** `security/SEC-002-fail-closed-authentication`  
**Dependencies:** None  
**Source assessment:** A2, C3 (interim shared-key hardening)

### Security objective

A production/external HTTP service must never become anonymously accessible because authentication was omitted or left at a repository default.

### Required remediation

1. Make secure behaviour the default.
2. Fail startup for externally hosted/production service configurations without authentication unless an explicit development-only opt-out is set.
3. Ensure the development bypass is:
   - explicit;
   - clearly named;
   - documented as unsafe;
   - unavailable/invalid in production deployment configuration.
4. While shared API keys remain supported, use an implementation designed for secret comparison (for example fixed-time comparison of fixed-length key material) rather than ordinary string comparison.
5. Do not attempt to solve tenant/object authorisation in this item; that belongs to SEC-006.

### Acceptance criteria

- Default production/external deployment cannot start anonymously.
- Explicit local-development mode can still be enabled intentionally.
- Existing authenticated deployments remain compatible.
- Shared-key comparison does not introduce an avoidable timing side channel.

### Required tests

- startup fails in production/external mode with auth disabled.
- local development opt-out works only when explicitly enabled.
- valid/invalid/revoked key cases.
- malformed/short/oversized key cases.
- existing Azure deployment remains authenticated.

### Completion record

- [x] Finding verified
- [x] Fail-closed startup policy implemented
- [x] Explicit dev-only escape hatch documented
- [x] Shared-key comparison hardened
- [x] Tests added
- [ ] PR opened (GitHub remote and PR tooling are unavailable; branch is ready for the Create PR workflow)
- [ ] PR merged
- [ ] Revalidated

**PR:** Prepared from `security/SEC-002-fail-closed-authentication`; GitHub remote/PR tooling unavailable in this environment.

**Commit(s):** The SEC-002 remediation commit on `security/SEC-002-fail-closed-authentication`.

**Notes:** Verified on base commit `108c458`: the checked-in service configuration enabled the web service but disabled `ServiceAuthorization`; `Program` still mapped every data endpoint with `HttpAuthEndpointFilter`, and that filter skipped all credential checks when authorization was disabled. A default or omitted setting therefore exposed upload, retrieval, and destructive HTTP operations anonymously. The remediation enables authentication by default and validates the authorization policy before service dependency construction or endpoint mapping. Disabled authentication is accepted only when both the hosting environment is exactly `Development` and the explicitly unsafe `AllowUnauthenticatedDevelopment` option is true; production, staging, missing, and lookalike environment names fail closed. Presented keys are SHA-256 hashed and compared with both configured rotation-key hashes using fixed-time comparison. Unit tests cover production/external startup rejection, explicit and implicit development modes, default behavior, both valid keys, invalid/revoked/short/empty/oversized/multi-value keys. Azure Container Apps configuration was checked and continues to explicitly enable API-key authentication. Equivalent active service authorization gates and key comparisons were searched; tenant/object authorization remains scoped to SEC-006. `git diff --check` passed; .NET builds/tests could not run because `dotnet` is not installed. Existing authenticated deployments remain configuration-compatible; intentionally anonymous development configurations must add the explicit bypass, while every externally hosted configuration must provide valid keys. Residual risk: shared API keys remain globally privileged bearer credentials until SEC-006/SEC-013; fixed-time digest comparison reduces an avoidable comparison timing signal but does not mitigate key theft, client-side leakage, brute-force attempts, or the absence of request rate limiting.

---

## SEC-003 — Remove complete RAG prompts from ordinary logs

**Status:** PR OPEN
**Priority:** P0
**Severity:** High
**Confidence:** High
**Branch:** `security/SEC-003-rag-log-redaction`
**Dependencies:** None
**Source assessment:** A5

### Security objective

Default production logging must not contain user questions, retrieved document content, complete prompts, embedded secrets, or equivalent sensitive RAG payloads.

### Required remediation

1. Remove full prompt logging from ordinary `Information` logging.
2. Replace it with bounded non-sensitive metadata such as:
   - correlation/request ID;
   - model/provider identifier where safe;
   - token/character counts;
   - timing/operation metadata.
3. If full prompt diagnostics remain available in development, route them exclusively through the repository's sensitive-data logging mechanism and preserve its development-only safeguards.
4. Review closely related prompt/answer logging paths for the same mistake.
5. Document operational action: previously collected telemetry may need retention/deletion review.

### Acceptance criteria

- A unique sentinel inserted into a question or retrieved fact never appears in default production logs.
- Streaming and non-streaming answer paths are covered.
- Logs remain useful for operational diagnosis without storing RAG content.

### Required tests

- capturing logger with question sentinel.
- capturing logger with retrieved-document sentinel.
- streaming/non-streaming paths.
- default production levels.
- sensitive development logger behaviour, if retained.

### Completion record

- [x] Finding verified
- [x] Unsafe log removed
- [x] Nearby logging paths reviewed
- [x] Tests added
- [x] Telemetry-retention follow-up documented
- [ ] PR opened (GitHub remote and PR tooling are unavailable; branch is ready for the Create PR workflow)
- [ ] PR merged
- [ ] Revalidated

**PR:** Prepared from `security/SEC-003-rag-log-redaction`; GitHub remote/PR tooling unavailable in this environment.
**Commit(s):** The SEC-003 remediation commit on `security/SEC-003-rag-log-redaction`.
**Verification notes:** Confirmed on base commit `d78dc75`: `AnswerGenerator.GenerateAnswerAsync` assembled the caller's question and retrieved facts into the complete RAG prompt, then emitted that prompt through ordinary `Information` logging before both streaming and non-streaming answer consumption. The same class already routed its other complete prompt and answer diagnostics through `SensitiveDataLogger`, which is disabled by default and can be enabled only in a Development environment. The remediation retains the ordinary prompt token-count diagnostic but removes prompt content from it. Unit tests exercise streamed and collected-complete-answer consumption with independent question and retrieved-fact sentinels and assert that neither reaches default `Information` logs. Nearby core search, prompt-generation, and answer logging paths were reviewed; sensitive prompt/answer diagnostics remain behind the existing development-only sensitive logger. Equivalent provider and ingestion logging paths were searched, but unrelated queue/provider response and search-query logging concerns were not changed. `git diff --check` passed; .NET builds/tests could not run because `dotnet` is not installed.
**Operational follow-up:** Operators must review retention and deletion requirements for telemetry collected before this remediation because historical logs can contain complete questions, retrieved document content, prompt overrides, and embedded secrets.
**Residual risk:** Explicitly enabled Development sensitive-data logging intentionally records full prompts and answers and must not feed production telemetry. Model/provider SDKs and external telemetry configuration remain separate trust boundaries and must be configured not to capture request or response bodies. This item does not remediate unrelated sensitive queue payloads, provider response bodies, URLs, identifiers, or vector-search query logging tracked by other security review work.

---

## SEC-004 — Remove Azure secret outputs and use secret references

**Status:** PR OPEN
**Priority:** P0  
**Severity:** High  
**Confidence:** High  
**Branch:** `security/SEC-004-azure-secret-handling`  
**Dependencies:** None  
**Source assessment:** A6

### Security objective

Service credentials must not be exposed through deployment outputs, deployment history, generated ARM output values, or plain Container App environment configuration.

### Required remediation

1. Remove secret-valued Bicep/module/root outputs.
2. Ensure generated/deployed templates do not expose the secret values as outputs.
3. Use Container Apps secret references and/or Key Vault references rather than plain environment values.
4. Preserve secure parameter semantics.
5. Document required rotation of previously deployed service keys because historical deployment/configuration state may already contain them.
6. Do not introduce new long-lived credentials.

### Acceptance criteria

- deployment inspection does not reveal service-key values.
- Container App env entries reference secrets rather than carrying cleartext values.
- normal deployment and application startup continue to work.

### Required tests/checks

- static Bicep/ARM test: no output derives from secure parameters.
- deployment validation: deployment show/output does not return service keys.
- Container App configuration validation for `secretRef`.
- key rotation/revocation test or documented deployment verification.

### Completion record

- [x] Finding verified
- [x] Secret outputs removed
- [x] Secret references implemented
- [x] IaC validation added
- [x] Rotation procedure documented
- [ ] PR opened (GitHub remote and PR tooling are unavailable; branch is ready for the Create PR workflow)
- [ ] PR merged
- [ ] Existing deployed keys rotated
- [ ] Revalidated

**PR:** Prepared from `security/SEC-004-azure-secret-handling`; GitHub remote/PR tooling unavailable in this environment.
**Commit(s):** The SEC-004 remediation commit on `security/SEC-004-azure-secret-handling`.
**Verification notes:** Confirmed on base commit `2e9cdd6`: both secure root service-key parameters were passed into non-secure Container App module parameters, stored directly in plain Container App environment-variable values, returned from that module, and returned again from the root deployment. The generated ARM template preserved each exposure, so callers able to inspect deployment outputs or Container App environment configuration could recover globally privileged service keys. The remediation preserves the root `secureString` inputs, marks the nested parameters `secureString`, stores each value in the Container App secret collection, changes both application environment entries to `secretRef`, and removes the module and root outputs. The checked-in ARM template is synchronized and an executable static validation checks secure nested parameter types, the absence of secret-derived outputs at every nested deployment, and exact secret-reference wiring. Equivalent outputs and environment entries under `infra/` were searched; unrelated Application Insights and Log Analytics platform configuration and identity/RBAC hardening were not changed. `python3 infra/tests/validate-secret-handling.py`, Python bytecode compilation, `jq` structural checks, `git diff --check`, and a secret-pattern scan passed. Bicep compilation and Azure deployment validation could not run because Azure/Bicep tooling is not installed; downloading the official Bicep binary was blocked by the environment's GitHub HTTP 403 response. .NET validation could not run because `dotnet` is not installed.
**Residual risk:** Existing deployments and their historical deployment/configuration records can retain the old key values; operators must rotate both keys using the documented procedure, verify the replacements, and revoke the exposed values. Azure deployment and Container App runtime behavior still require validation in a subscription. Container App secrets protect keys from ordinary configuration display but remain accessible to principals with sufficiently privileged Azure resource access; RBAC reduction is tracked separately by SEC-012.
**Rotation status:** Required for every pre-remediation deployment; procedure documented, execution remains an operator responsibility.

---

## SEC-005 — Harden web/.url ingestion against SSRF and unbounded downloads

**Status:** PR OPEN
**Priority:** P0  
**Severity:** High  
**Confidence:** High  
**Branch:** `security/SEC-005-ssrf-url-ingestion`  
**Dependencies:** SEC-002 recommended but not technically required  
**Source assessment:** A4

### Security objective

Untrusted document/web input must not make the service connect to loopback, private, link-local, metadata, reserved or otherwise prohibited destinations, including through DNS or redirects.

### Required remediation

1. Decide and document whether public `.url` upload remains supported.
2. Prefer disabling `.url` handling at the public upload boundary unless explicitly enabled.
3. Put the outbound destination policy in the actual HTTP transport path used by all web fetches.
4. Validate DNS-resolved addresses, including IPv6 and IPv4-mapped IPv6.
5. Reject loopback, private, link-local, multicast, unspecified, reserved and cloud metadata destinations.
6. Disable automatic redirects; validate every redirect hop before following it.
7. Defend against DNS rebinding; do not validate one address and then connect to an independently re-resolved destination.
8. Preserve TLS hostname validation.
9. Prefer HTTPS; document any intentional HTTP allowance.
10. Add:
    - connect/request timeouts;
    - maximum redirects;
    - maximum response bytes;
    - bounded buffering/streaming;
    - acceptable content-type policy;
    - cancellation propagation.

### Acceptance criteria

- public URL ingestion cannot access internal/metadata destinations through direct addressing, DNS or redirect tricks.
- oversized/slow/endless responses cannot consume unbounded resources.
- legitimate supported public HTTPS ingestion still works.

### Required tests

- localhost / `127.0.0.1`.
- RFC1918.
- link-local/cloud metadata.
- IPv6 loopback/link-local/ULA.
- IPv4-mapped IPv6.
- alternate IPv4 textual/encoding forms where the platform resolves them.
- DNS → private address.
- public → private redirect.
- redirect loops / too many redirects.
- DNS rebinding simulation.
- oversized/chunked/no-content-length/slow/endless responses.
- valid public HTTPS regression.

### Completion record

- [x] Vulnerability reproduced/traced
- [x] `.url` exposure decision documented
- [x] Transport-level destination policy implemented
- [x] Redirect policy implemented
- [x] DNS/rebinding handling implemented
- [x] Response/time limits implemented
- [x] Adversarial tests added
- [ ] PR opened (GitHub remote and PR tooling are unavailable; branch is ready for the Create PR workflow)
- [ ] PR merged
- [ ] Revalidated

**PR:** Prepared from `security/SEC-005-ssrf-url-ingestion`; GitHub remote/PR tooling unavailable in this environment.
**Commit(s):** The SEC-005 remediation commit on `security/SEC-005-ssrf-url-ingestion`.
**Verification notes:** Verified on base commit `80e2df6`: an authenticated caller could upload a `.url` file or call `ImportWebPageAsync`; the extraction handler passed its contents to the default `WebScraper`. The API validation only compared textual IPv4 prefixes, permitted HTTP, did not resolve hostnames, and was bypassed by direct `.url` upload. `WebScraper` used a default redirect-following `HttpClient`, buffered the entire response without a limit, and had no request deadline. This allowed direct, DNS-based, alternate-address, and redirect SSRF as well as unbounded downloads. The remediation disables `.url` files at the public upload boundary by default, requires HTTPS in the fetch transport, resolves and rejects any non-public IPv4/IPv6 destination at every hop, disables automatic redirects, pins the default transport connection to a validated DNS result, preserves normal TLS hostname verification, applies a 30-second request/connect deadline, limits redirects to five and bodies to 10 MiB while streaming, and restricts response media types. Unit tests cover loopback, private, link-local/metadata, IPv6 ULA/link-local/multicast, IPv4-mapped IPv6, public addresses, HTTP, private redirects, chunked oversized bodies, and valid bounded HTTPS content. Equivalent default `IWebScraper` construction and `.url` ingestion paths were reviewed; provider API clients and operator-supplied custom scrapers are separate trusted configuration and were not changed. `git diff --check` passed; .NET builds/tests could not run because `dotnet` is not installed.
**Residual network-policy assumptions:** Operators enabling `AllowWebPageUploads` must restrict service egress as defence in depth. A caller-supplied `HttpClient` or custom `IWebScraper` is trusted startup configuration and must provide equivalent DNS pinning; the built-in scraper still performs destination, redirect, protocol, size, type and deadline checks with a supplied client, but cannot control that client's connection resolution. DNS answers containing any prohibited address fail closed, which can reject mixed public/private deployments. The fixed limits are intentionally conservative and not yet configurable; broader centralized limit configuration belongs to SEC-008.

---

# P1 — Security architecture and material weaknesses

## SEC-006 — Introduce trusted principals and resource-level authorisation

**Status:** OPEN  
**Priority:** P1  
**Severity:** High  
**Confidence:** High  
**Branch:** `security/SEC-006-resource-authorization`  
**Dependencies:** SEC-002  
**Source assessment:** A2, A3, C4

### Security objective

Authentication must establish a trusted principal, and every security-sensitive operation must authorise that principal against the specific tenant/index/document/action being requested.

### Architectural scope

This item intentionally consolidates the overlapping root cause behind:
- no tenant/user/document ownership model;
- IDOR/BOLA across primary resources;
- caller-controlled index and filter isolation;
- global-key lack of attribution/least privilege.

### Required remediation

Before coding, produce a short design note within the PR describing:
- trusted principal representation;
- tenant/user/service identity claims;
- role/permission model;
- ownership metadata model;
- how existing single-user deployments remain compatible;
- how mandatory security filters are enforced across storage/vector providers.

Implementation must:

1. Integrate with ASP.NET Core authentication/authorization or the repository's chosen standard identity mechanism.
2. Add a narrow authorization service with operation + resource checks.
3. Separate at least read, ingest/write and destructive/admin permissions.
4. Store trusted ownership metadata separately from caller-controlled tags.
5. Derive mandatory tenant/user constraints from trusted identity.
6. Combine mandatory constraints with caller filters; caller input must never remove or override them.
7. Enforce equivalent isolation for:
   - list/index discovery;
   - upload/overwrite;
   - status;
   - search;
   - ask;
   - download;
   - delete-document;
   - delete-index.
8. Avoid unauthorized-resource enumeration through materially different responses.
9. Produce structured, non-sensitive audit events containing principal/resource/action/result identifiers.
10. Keep authorization deterministic and independent of LLM output.

### Acceptance criteria

- two tenants can use the same logical document identifiers without cross-access.
- no endpoint can cross tenant/user boundaries by changing index, ID, tags, filters, context args or other caller metadata.
- destructive operations require a suitably privileged principal.
- each security-sensitive action is attributable to a principal.
- provider translations preserve mandatory tenant constraints.

### Required tests

Endpoint authorization matrix:
- anonymous;
- invalid/revoked identity;
- reader;
- writer;
- administrator.

Cross-tenant tests for:
- list;
- search;
- ask;
- status;
- download;
- upload/overwrite;
- delete-document;
- delete-index.

Forgery/bypass tests:
- caller tags;
- caller filters;
- alternate index names;
- identical IDs across tenants;
- context arguments;
- reserved tag attempts;
- provider-specific mandatory-filter translation.

### Completion record

- [ ] Design note reviewed
- [ ] Trusted principal implemented
- [ ] Ownership model implemented
- [ ] Resource authorization service implemented
- [ ] Endpoint matrix covered
- [ ] Provider isolation tests added
- [ ] Audit attribution added
- [ ] Bypass review completed
- [ ] PR opened
- [ ] PR merged
- [ ] Independent cross-tenant revalidation completed

**PR:**  
**Commit(s):**  
**Design notes:**  
**Compatibility impact:**  

---

## SEC-007 — Sanitize public errors and add correlation IDs

**Status:** OPEN  
**Priority:** P1  
**Severity:** Medium  
**Confidence:** High  
**Branch:** `security/SEC-007-public-error-sanitization`  
**Dependencies:** None  
**Source assessment:** A7

### Security objective

Remote clients receive stable, non-sensitive error codes/messages. Internal exception details remain available only through appropriately protected diagnostic channels.

### Required remediation

- remove raw `Exception.Message` and exception type names from wire responses.
- use stable public error codes/messages.
- include an opaque correlation ID.
- ensure operator logs use the same correlation ID.
- do not expose local paths, provider endpoints, connection strings, internal hostnames, document content, stack traces or injected secret data.
- review upload, ask (streaming and non-streaming), download and request-size/error paths.

### Required tests

Trigger failures in:
- filesystem;
- parser;
- model/provider;
- vector store;
- queue;
- outbound HTTP;
- request size/validation.

Assert no:
- local paths;
- hostnames;
- connection strings;
- fully qualified exception types;
- stack traces;
- document content;
- sentinel secrets.

### Completion record

- [ ] Finding verified
- [ ] Common public error model implemented/reused
- [ ] Correlation IDs wired
- [ ] Error-path tests added
- [ ] PR opened
- [ ] PR merged
- [ ] Revalidated

**PR:**  
**Commit(s):**  

---

## SEC-008 — Bound resource consumption across HTTP, web fetch, parsing, generation, queue and storage

**Status:** OPEN  
**Priority:** P1  
**Severity:** Medium–High  
**Confidence:** Medium–High  
**Branch:** `security/SEC-008-resource-limits`  
**Dependencies:** SEC-005 for web-fetch transport limits where possible  
**Source assessment:** B2, B3, DoS conclusion

### Security objective

No ordinary caller or single hostile document can trigger unbounded CPU, memory, network, queue, storage or model-cost consumption.

### Required remediation

Define centrally configurable server-side ceilings for:
- request/file count and per-file bytes;
- decompressed OpenXML bytes/entries;
- PDF pages / extracted text;
- HTML nodes/text/output;
- parsing time and cancellation;
- web response bytes/time;
- retrieval match count;
- answer output tokens;
- numeric model controls;
- concurrent work;
- queued work;
- per-principal/tenant storage/document counts where SEC-006 identity exists;
- model-cost/rate controls where feasible.

Do not rely exclusively on HTTP 429 if expensive asynchronous work has already been queued.

### Required tests

- ZIP bombs / excessive OpenXML entries/shared strings.
- high-page/pathological PDFs.
- deeply nested/large HTML.
- parser cancellation.
- huge/negative/NaN/infinite/malformed generation overrides.
- queue/concurrency saturation.
- storage quota behaviour when identity/tenant model is available.
- deterministic, sanitized rejection.

### Completion record

- [ ] Limits design documented
- [ ] Boundary limits implemented
- [ ] Worker/queue limits implemented
- [ ] Parser limits implemented
- [ ] Generation/retrieval limits implemented
- [ ] Adversarial tests added
- [ ] PR opened
- [ ] PR merged
- [ ] Load/abuse revalidation completed

**PR:**  
**Commit(s):**  

---

## SEC-009 — Restrict privileged context overrides and externally selectable pipeline steps

**Status:** OPEN  
**Priority:** P1  
**Severity:** Medium  
**Confidence:** High for capability  
**Branch:** `security/SEC-009-context-and-pipeline-controls`  
**Dependencies:** SEC-006 strongly recommended  
**Source assessment:** B2, B5

### Security objective

Untrusted callers may only control explicitly safe customization fields and public pipeline operations.

### Required remediation

1. Classify request context keys into:
   - safe caller controls;
   - trusted application controls;
   - operator-only controls.
2. Prevent ordinary principals from replacing the entire RAG prompt/fact template or exceeding operator-defined retrieval/generation ceilings.
3. Maintain a server-side allowlist of externally selectable pipeline steps.
4. Treat custom handler assembly configuration as privileged startup configuration.
5. Require configured handler binaries to come from a trusted/read-only application location.
6. Consider allowlist/hash/signature validation for custom handler assemblies.
7. Reject traversal, writable-directory and symlinked handler locations where applicable.

### Required tests

- prompt override as ordinary vs privileged principal.
- huge/invalid numeric overrides.
- selection of private/admin pipeline step.
- unlisted handler.
- traversal/writable/symlink handler assembly path.
- legitimate trusted extension compatibility.

### Completion record

- [ ] Context key classification documented
- [ ] Role checks/bounds implemented
- [ ] Pipeline allowlist implemented
- [ ] Handler configuration hardened
- [ ] Tests added
- [ ] PR opened
- [ ] PR merged
- [ ] Revalidated

**PR:**  
**Commit(s):**  

---

## SEC-010 — RAG prompt-injection resilience and downstream trust policy

**Status:** OPEN  
**Priority:** P2  
**Severity:** Medium  
**Confidence:** High for answer manipulation; Low for privilege escalation in core service  
**Branch:** `security/SEC-010-prompt-injection-resilience`  
**Dependencies:** SEC-006 recommended  
**Source assessment:** B1

### Security objective

Retrieved content is always treated as untrusted data, provenance is preserved outside model discretion, and model output is never implicitly trusted for privileged actions.

### Required remediation

- clearly delimit retrieved content as untrusted data.
- strengthen system/instruction separation without claiming prompt wording is a security boundary.
- preserve citation/provenance data independently of model-generated claims.
- document and enforce that model output cannot directly authorize or trigger privileged operations.
- where downstream integrations execute actions, require deterministic validation and fresh authorization.
- consider injection detection only as defence in depth.

### Required tests/evaluation

Adversarial retrieved documents attempting to:
- ignore system/application instructions;
- reveal unrelated retrieved context;
- fabricate citations;
- output attacker-selected URLs/commands;
- impersonate system messages.

Evaluate representative supported generators.  
Where tool-using/downstream integrations exist, prove generated output cannot invoke privileged actions without deterministic validation.

### Completion record

- [ ] Core behaviour verified
- [ ] Prompt/data separation improved
- [ ] Provenance behaviour verified
- [ ] Downstream trust policy documented
- [ ] Adversarial evaluation added
- [ ] PR opened
- [ ] PR merged
- [ ] Revalidated

**PR:**  
**Commit(s):**  

---

# P2 — Supply chain and cloud hardening

## SEC-011 — Dependency, SBOM and container vulnerability baseline

**Status:** OPEN  
**Priority:** P2  
**Severity:** Unrated pending audit  
**Confidence:** High that current assessment is incomplete  
**Branch:** `security/SEC-011-supply-chain-baseline`  
**Dependencies:** None  
**Source assessment:** B4

### Security objective

Establish a reproducible vulnerability baseline covering NuGet transitives, native dependencies and the built container image.

### Required work

At minimum run in an appropriate .NET environment:

`dotnet list KernelMemory.sln package --vulnerable --include-transitive --format json`

Also:
- generate an SBOM;
- inspect transitive/native dependencies;
- scan the built container image;
- review base-image pinning/update policy;
- establish an archived-fork dependency patch policy.

### Handling discoveries

Do **not** silently bundle dependency upgrades into this baseline item if they are substantial.

For each actionable vulnerable dependency:
- create a child backlog item `SEC-011.x`;
- record affected package/version/path/advisory;
- confirm reachability where feasible;
- assign a dedicated upgrade/remediation PR when appropriate.

### Completion record

- [ ] NuGet advisory audit completed
- [ ] SBOM generated
- [ ] Native dependency review completed
- [ ] Container scan completed
- [ ] Patch/update policy documented
- [ ] Child findings created as needed
- [ ] PR opened for tooling/policy changes, if any
- [ ] Baseline recorded

**PR:**  
**Artifacts/results:**  

---

## SEC-012 — Azure least privilege, ingress and Swagger hardening

**Status:** OPEN  
**Priority:** P2  
**Severity:** Low–Medium  
**Confidence:** High  
**Branch:** `security/SEC-012-azure-hardening`  
**Dependencies:** SEC-004 recommended  
**Source assessment:** C1, C2

### Security objective

Reduce cloud blast radius and unnecessary public discovery surface without breaking required application behaviour.

### Required remediation

- remove overlapping/broader Azure RBAC assignments where narrower roles suffice.
- scope roles to the narrowest practical resource.
- verify runtime requirements before removing permissions.
- define production ingress policy:
  - prefer private ingress or controlled gateway/WAF where compatible;
  - if public ingress is intentional, require explicit configuration/documentation.
- disable Swagger in production or protect it with separate administrative authorization.

### Required tests/checks

- IaC role-assignment assertions.
- end-to-end runtime tests after role reduction.
- negative tests showing forbidden administrative actions fail.
- production Swagger inaccessible anonymously.
- production ingress state matches explicit policy.

### Completion record

- [ ] Required Azure operations mapped
- [ ] RBAC reduced
- [ ] Ingress policy implemented
- [ ] Swagger production policy implemented
- [ ] Deployment tests added
- [ ] PR opened
- [ ] PR merged
- [ ] Revalidated

**PR:**  
**Commit(s):**  

---

# P3 — Strategic identity modernization

## SEC-013 — Replace global service keys with scoped standard identities

**Status:** OPEN  
**Priority:** P3  
**Severity:** High architectural risk / strategic remediation  
**Confidence:** High  
**Branch:** `security/SEC-013-identity-modernization`  
**Dependencies:** SEC-006  
**Source assessment:** C4 and long-term recommendation from A2/A6

### Security objective

Retire long-lived globally privileged shared API keys as the primary client identity model.

### Required design outcome

Use standards-based scoped identities appropriate to deployment, for example:
- OIDC/JWT identities for human/application callers;
- workload identity / managed identity for Azure service-to-service scenarios where applicable.

The design must support:
- named principals;
- scoped roles/claims;
- expiry;
- revocation;
- key/credential rotation;
- tenant/resource authorization integration;
- auditable attribution.

Do not assume managed identity is suitable for every external/non-Azure client.

### Required tests

- identity expiry/revocation.
- role boundaries.
- tenant/resource authorization integration.
- service-to-service identity.
- audit attribution.
- migration/compatibility strategy.

### Completion record

- [ ] Identity design approved
- [ ] Migration plan documented
- [ ] Standard identity support implemented
- [ ] Shared-key deprecation path documented
- [ ] Tests added
- [ ] PR(s) opened
- [ ] Migration completed
- [ ] Shared keys retired where feasible

**PR(s):**  
**Notes:**  

---

# Recommended execution order

Codex should normally take the first `OPEN` item below whose dependencies are satisfied:

1. `SEC-001` — filesystem containment
2. `SEC-002` — fail-closed authentication
3. `SEC-003` — RAG log redaction
4. `SEC-004` — Azure secret handling
5. `SEC-005` — SSRF / URL ingestion
6. `SEC-007` — public error sanitization
7. `SEC-006` — trusted principals and resource authorization
8. `SEC-008` — resource limits
9. `SEC-009` — context/pipeline controls
10. `SEC-010` — prompt-injection resilience
11. `SEC-011` — dependency/SBOM/container baseline
12. `SEC-012` — Azure hardening
13. `SEC-013` — strategic identity modernization

The order is intentionally not identical to severity alone. Small changes that remove broad exposure or sensitive-data leakage are scheduled early; the large authorization redesign follows after immediate containment measures.

---

# Codex worker protocol

When asked to "work the security backlog", Codex must:

1. Read `AGENTS.md` and this file.
2. Select **only one** `OPEN` item: the highest-priority item in the recommended execution order whose dependencies are satisfied.
3. Verify the current vulnerability/weakness against the latest `main`.
4. Create the backlog-specified branch from the latest `main`.
5. Change the item's status to `VERIFYING`, then `IN PROGRESS` once confirmed.
6. Implement the smallest complete remediation.
7. Add the required regression/adversarial tests.
8. Run repository-required validation from `AGENTS.md` plus item-specific checks.
9. Review the complete diff and attempt to bypass the fix.
10. Search for equivalent vulnerable paths.
11. Update this backlog entry with verification, test, residual-risk and PR details.
12. Commit the changes to the dedicated branch.
13. Open a PR against `main` if the environment permits; otherwise leave the branch/change ready for the Codex Create PR flow.
14. Set status to `PR OPEN`.
15. **STOP. Do not merge and do not start another backlog item.**

If a finding is not reproducible:
- set it to `NOT REPRODUCIBLE`;
- document exactly what was checked and why the original attack path does not hold;
- do not introduce a speculative "fix";
- open a documentation-only PR only if repository policy requires the backlog change to be preserved.

---

# Final revalidation

After P0 and P1 items have been merged, run a fresh read-only security assessment against the updated `main`.

For every original finding, classify it as:
- Remediated
- Partially remediated
- Still exploitable
- Unable to verify

The revalidation must also look for:
- bypasses of remediation;
- equivalent vulnerable paths;
- security regressions;
- changes in trust boundaries;
- new issues introduced by architectural authorization changes.

Do not close a material finding solely because its implementation PR was merged. Close it after independent revalidation.
