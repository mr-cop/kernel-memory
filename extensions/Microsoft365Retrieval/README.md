# Microsoft 365 secure retrieval

This extension performs query-time, delegated-user Microsoft Graph Search. It never ingests or persists Microsoft 365 content. See [architecture](../../docs/architecture/secure-microsoft365-retrieval.md) and [security invariants](../../docs/security/microsoft365-security-invariants.md).

## Functional security harness

Configure a non-production tenant/library with `public.docx`, `finance.docx`, and sensitivity-protected `restricted-rd.docx`. Grant identities representing standard, Finance, R&D, and test-owner users only their intended SharePoint/label rights. Set `KM_M365_FUNCTIONAL_BASE_URL` and acquire each identity's token outside the repository; expose tokens to the test process through `KM_M365_STANDARD_TOKEN`, `KM_M365_FINANCE_TOKEN`, and `KM_M365_RD_TOKEN`. Never commit them.

Run `dotnet test extensions/Microsoft365Retrieval/Microsoft365Retrieval.FunctionalTests/Microsoft365Retrieval.FunctionalTests.csproj`. The harness asserts forbidden sentinels never arrive from `/secure/search`; it does not test post-retrieval filtering. Use only synthetic, non-production content.
