// Copyright (c) Microsoft. All rights reserved.

using System.Security.Claims;

namespace Microsoft.KernelMemory.Security;

/// <summary>Identity established by the authenticated hosting boundary.</summary>
public interface IRequestIdentity
{
    string TenantId { get; }
    string ObjectId { get; }
    ClaimsPrincipal Principal { get; }
}
