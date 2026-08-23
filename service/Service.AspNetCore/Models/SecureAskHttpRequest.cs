// Copyright (c) Microsoft. All rights reserved.

namespace Microsoft.KernelMemory.Service.AspNetCore.Models;

public sealed class SecureAskHttpRequest
{
    public string Question { get; set; } = string.Empty;
    public int Limit { get; set; } = 10;
}
