// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.KernelMemory.Security;

namespace Microsoft.KernelMemory.Service.AspNetCore;

public sealed class HttpRequestIdentityProvider : IRequestIdentityProvider
{
    private readonly IHttpContextAccessor _accessor;
    public HttpRequestIdentityProvider(IHttpContextAccessor accessor) => this._accessor = accessor;

    public IRequestIdentity GetCurrentIdentity()
    {
        ClaimsPrincipal? principal = this._accessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true) { throw new UnauthorizedAccessException("Authentication is required."); }
        string? tenantId = principal.FindFirstValue("tid");
        string? objectId = principal.FindFirstValue("oid");
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(objectId))
        {
            throw new UnauthorizedAccessException("Required immutable Microsoft Entra identity claims are missing.");
        }
        return new RequestIdentity(tenantId, objectId, principal);
    }
}
