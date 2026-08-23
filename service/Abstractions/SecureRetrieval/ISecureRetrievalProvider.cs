// Copyright (c) Microsoft. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Microsoft.KernelMemory.Security;

namespace Microsoft.KernelMemory.SecureRetrieval;

/// <summary>Retrieves transient, source-authorized facts without using KM storage.</summary>
public interface ISecureRetrievalProvider
{
    Task<SecureRetrievalResult> SearchAsync(SecureRetrievalRequest request, IRequestIdentity identity, CancellationToken cancellationToken);
}
