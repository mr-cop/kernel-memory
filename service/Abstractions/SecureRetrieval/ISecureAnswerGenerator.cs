// Copyright (c) Microsoft. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.KernelMemory.SecureRetrieval;

/// <summary>Generates an answer from already-authorized transient facts.</summary>
public interface ISecureAnswerGenerator
{
    Task<SecureAskResult> GenerateAsync(string question, SecureRetrievalResult retrieval, CancellationToken cancellationToken);
}
