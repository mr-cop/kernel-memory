// Copyright (c) Microsoft. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Identity.Web;
using Microsoft.KernelMemory.Security;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

internal sealed class MicrosoftIdentityWebDelegatedTokenProvider : IDelegatedMicrosoftTokenProvider
{
    private readonly ITokenAcquisition _tokenAcquisition;
    public MicrosoftIdentityWebDelegatedTokenProvider(ITokenAcquisition tokenAcquisition) => this._tokenAcquisition = tokenAcquisition;

    public Task<string> GetTokenAsync(IRequestIdentity identity, string[] scopes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return this._tokenAcquisition.GetAccessTokenForUserAsync(scopes, tenantId: identity.TenantId, user: identity.Principal);
    }
}
