// Copyright (c) Microsoft. All rights reserved.

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.KernelMemory.SecureRetrieval;

namespace Microsoft.KernelMemory.Microsoft365Retrieval;

public static class DependencyInjection
{
    public static IServiceCollection AddMicrosoft365Retrieval(this IServiceCollection services, Microsoft365RetrievalConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        services.AddSingleton(config);
        services.AddScoped<IDelegatedMicrosoftTokenProvider, MicrosoftIdentityWebDelegatedTokenProvider>();
        services.AddHttpClient<Microsoft365RetrievalClient>(client => client.Timeout = System.Threading.Timeout.InfiniteTimeSpan);
        services.AddScoped<ISecureRetrievalProvider, Microsoft365RetrievalProvider>();
        return services;
    }
}
