// Copyright (c) Microsoft. All rights reserved.

using System.Collections.Generic;

namespace Microsoft.KernelMemory.SecureRetrieval;

public sealed record SecureRetrievalRequest(string Query, int Limit = 10);
public sealed record SecureSourceReference(string Provider, string SourceId, string Url);
public sealed record SecureRetrievalHit(string Text, string Title, double Relevance, SecureSourceReference Source);
public sealed record SecureRetrievalResult(IReadOnlyList<SecureRetrievalHit> Results);
public sealed record SecureAskResult(string Answer, IReadOnlyList<SecureSourceReference> Citations);
