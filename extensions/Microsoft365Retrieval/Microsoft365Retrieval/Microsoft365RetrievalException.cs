// Copyright (c) Microsoft. All rights reserved.

using System;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public sealed class Microsoft365RetrievalException : Exception
{
    public Microsoft365RetrievalException(string message) : base(message) { }
    public Microsoft365RetrievalException(string message, Exception innerException) : base(message, innerException) { }
}
