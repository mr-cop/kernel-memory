// Copyright (c) Microsoft. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Microsoft.KernelMemory.Security;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public interface IDelegatedMicrosoftTokenProvider
{
    Task<string> GetTokenAsync(IRequestIdentity identity, string[] scopes, CancellationToken cancellationToken);
}
