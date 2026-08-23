// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.KernelMemory.SecureRetrieval;
using Microsoft.KernelMemory.Security;
using Microsoft.KernelMemory.Service.AspNetCore.Models;

namespace Microsoft.KernelMemory.Service.AspNetCore;

public static class SecureRetrievalEndpoints
{
    public static IEndpointRouteBuilder AddSecureRetrievalEndpoints(this IEndpointRouteBuilder builder)
    {
        RouteGroupBuilder group = builder.MapGroup("/secure").RequireAuthorization();
        group.MapPost("/search", SearchAsync).Produces<SecureRetrievalResult>().ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost("/ask", AskAsync).Produces<SecureAskResult>().ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return builder;
    }

    private static async Task<IResult> SearchAsync(SecureSearchHttpRequest request, IRequestIdentityProvider identityProvider,
        ISecureRetrievalProvider retrievalProvider, CancellationToken cancellationToken)
    {
        try
        {
            IRequestIdentity identity = identityProvider.GetCurrentIdentity();
            SecureRetrievalResult result = await retrievalProvider.SearchAsync(
                new SecureRetrievalRequest(request.Query, request.Limit), identity, cancellationToken).ConfigureAwait(false);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(title: "Microsoft 365 retrieval timed out", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception)
        {
            return Results.Problem(title: "Microsoft 365 retrieval failed", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> AskAsync(SecureAskHttpRequest request, IRequestIdentityProvider identityProvider,
        ISecureRetrievalProvider retrievalProvider, ISecureAnswerGenerator answerGenerator, CancellationToken cancellationToken)
    {
        try
        {
            IRequestIdentity identity = identityProvider.GetCurrentIdentity();
            SecureRetrievalResult retrieval = await retrievalProvider.SearchAsync(
                new SecureRetrievalRequest(request.Question, request.Limit), identity, cancellationToken).ConfigureAwait(false);
            SecureAskResult answer = await answerGenerator.GenerateAsync(request.Question, retrieval, cancellationToken).ConfigureAwait(false);
            return Results.Ok(answer);
        }
        catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(title: "Microsoft 365 retrieval timed out", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception)
        {
            return Results.Problem(title: "Secure answer generation failed", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
