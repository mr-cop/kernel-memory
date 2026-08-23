// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Security.Claims;

namespace Microsoft.KernelMemory.Security;

/// <summary>An immutable authenticated request identity.</summary>
public sealed class RequestIdentity : IRequestIdentity
{
    public RequestIdentity(string tenantId, string objectId, ClaimsPrincipal principal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity?.IsAuthenticated != true) { throw new UnauthorizedAccessException("An authenticated identity is required."); }
        this.TenantId = tenantId;
        this.ObjectId = objectId;
        this.Principal = principal;
    }

    public string TenantId { get; }
    public string ObjectId { get; }
    public ClaimsPrincipal Principal { get; }
}
