// Copyright (c) Microsoft. All rights reserved.

using Microsoft.Extensions.Logging;
using Microsoft.KernelMemory;
using Microsoft.KernelMemory.AI;
using Microsoft.KernelMemory.Search;
using Moq;

namespace Microsoft.KM.Core.UnitTests.Search;

#pragma warning disable KMEXP05
public sealed class AnswerGeneratorTest
{
    private const string QuestionSentinel = "QUESTION-SECRET-9081";
    private const string FactSentinel = "FACT-SECRET-7162";

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItDoesNotLogRagContentWhenStreamingAnAnswer()
    {
        var logs = new List<string>();
        using ILoggerFactory loggerFactory = CreateLoggerFactory(logs);
        var target = CreateTarget(loggerFactory);

        await foreach (MemoryAnswer _ in target.GenerateAnswerAsync(
                           QuestionSentinel, CreateResult(), null, CancellationToken.None))
        {
        }

        Assert.DoesNotContain(logs, x => x.Contains(QuestionSentinel, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, x => x.Contains(FactSentinel, StringComparison.Ordinal));
        Assert.Contains(logs, x => x.Contains("RAG prompt size: 42 tokens", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "UnitTest")]
    public async Task ItDoesNotLogRagContentWhenCollectingACompleteAnswer()
    {
        var logs = new List<string>();
        using ILoggerFactory loggerFactory = CreateLoggerFactory(logs);
        var target = CreateTarget(loggerFactory);

        List<MemoryAnswer> answers = await target.GenerateAnswerAsync(
            QuestionSentinel, CreateResult(), null, CancellationToken.None).ToListAsync();

        Assert.NotEmpty(answers);
        Assert.DoesNotContain(logs, x => x.Contains(QuestionSentinel, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, x => x.Contains(FactSentinel, StringComparison.Ordinal));
    }

    private static AnswerGenerator CreateTarget(ILoggerFactory loggerFactory)
    {
        var textGenerator = new Mock<ITextGenerator>();
        textGenerator.SetupGet(x => x.MaxTokenTotal).Returns(1000);
        textGenerator.Setup(x => x.CountTokens(It.IsAny<string>())).Returns(42);
        textGenerator
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<TextGenerationOptions>(), It.IsAny<CancellationToken>()))
            .Returns(GenerateAnswer());

        return new AnswerGenerator(textGenerator.Object, loggerFactory: loggerFactory);
    }

    private static ILoggerFactory CreateLoggerFactory(List<string> logs)
    {
        return LoggerFactory.Create(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new CapturingLoggerProvider(logs));
        });
    }

    private static SearchClientResult CreateResult()
    {
        SearchClientResult result = SearchClientResult.AskResultInstance("question", "empty", "unsafe", 1, 1000);
        result.Facts.Append(FactSentinel);
        result.FactsAvailableCount = 1;
        result.FactsUsedCount = 1;
        return result;
    }

    private static async IAsyncEnumerable<GeneratedTextContent> GenerateAnswer()
    {
        await Task.Yield();
        yield return new GeneratedTextContent("answer");
    }

    private sealed class CapturingLoggerProvider(List<string> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(logs);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(List<string> logs) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (this.IsEnabled(logLevel))
            {
                logs.Add(formatter(state, exception));
            }
        }
    }
}
