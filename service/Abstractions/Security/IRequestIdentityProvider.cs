// Copyright (c) Microsoft. All rights reserved.

namespace Microsoft.KernelMemory.Security;

/// <summary>Reads identity only from the host's trusted authentication context.</summary>
public interface IRequestIdentityProvider
{
    IRequestIdentity GetCurrentIdentity();
}
