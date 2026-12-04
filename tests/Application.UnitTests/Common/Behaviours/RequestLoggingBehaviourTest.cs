using CSharpFunctionalExtensions;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Common.Behaviours;
using VibraHeka.Application.Common.Exceptions;

namespace VibraHeka.Application.UnitTests.Common.Behaviours;

public record TestLoggingUnitRequest : IRequest<Result>;

public record TestLoggingTypedRequest : IRequest<Result<string>>;

[TestFixture]
public class RequestLoggingBehaviourTest
{
    [Test]
    public async Task ShouldLogWarningWhenNextReturnsUnitResultFailure()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingUnitRequest, Result>>> loggerMock =
            CreateLoggerMock<TestLoggingUnitRequest, Result>();
        RequestLoggingBehaviour<TestLoggingUnitRequest, Result> behaviour = new(loggerMock.Object);
        Result expectedResult = Result.Failure("UNIT_FAILURE_CODE");

        // When
        Result result = await behaviour.Handle(
            new TestLoggingUnitRequest(),
            _ => Task.FromResult(expectedResult),
            CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo("UNIT_FAILURE_CODE"));

        VerifyLog(loggerMock, LogLevel.Debug, Times.Once(), message => message.Contains(nameof(TestLoggingUnitRequest)));
        VerifyLog(loggerMock, LogLevel.Warning, Times.Once(),
            message => message.Contains(nameof(TestLoggingUnitRequest)) && message.Contains("UNIT_FAILURE_CODE"));
        VerifyLog(loggerMock, LogLevel.Information, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public async Task ShouldLogWarningWhenNextReturnsTypedResultFailure()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>>>> loggerMock =
            CreateLoggerMock<TestLoggingTypedRequest, Result<string>>();
        RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>> behaviour = new(loggerMock.Object);
        Result<string> expectedResult = Result.Failure<string>("TYPED_FAILURE_CODE");

        // When
        Result<string> result = await behaviour.Handle(
            new TestLoggingTypedRequest(),
            _ => Task.FromResult(expectedResult),
            CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo("TYPED_FAILURE_CODE"));

        VerifyLog(loggerMock, LogLevel.Debug, Times.Once(), message => message.Contains(nameof(TestLoggingTypedRequest)));
        VerifyLog(loggerMock, LogLevel.Warning, Times.Once(),
            message => message.Contains(nameof(TestLoggingTypedRequest)) && message.Contains("TYPED_FAILURE_CODE"));
        VerifyLog(loggerMock, LogLevel.Information, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public async Task ShouldLogInformationWhenNextReturnsUnitResultSuccess()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingUnitRequest, Result>>> loggerMock =
            CreateLoggerMock<TestLoggingUnitRequest, Result>();
        RequestLoggingBehaviour<TestLoggingUnitRequest, Result> behaviour = new(loggerMock.Object);

        // When
        Result result = await behaviour.Handle(
            new TestLoggingUnitRequest(),
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None);

        // Then
        Assert.That(result.IsSuccess, Is.True);

        VerifyLog(loggerMock, LogLevel.Debug, Times.Once(), message => message.Contains(nameof(TestLoggingUnitRequest)));
        VerifyLog(loggerMock, LogLevel.Information, Times.Once(),
            message => message.Contains(nameof(TestLoggingUnitRequest)) && message.Contains("succeeded"));
        VerifyLog(loggerMock, LogLevel.Warning, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public async Task ShouldLogInformationWhenNextReturnsTypedResultSuccess()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>>>> loggerMock =
            CreateLoggerMock<TestLoggingTypedRequest, Result<string>>();
        RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>> behaviour = new(loggerMock.Object);

        // When
        Result<string> result = await behaviour.Handle(
            new TestLoggingTypedRequest(),
            _ => Task.FromResult(Result.Success("ok")),
            CancellationToken.None);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.EqualTo("ok"));

        VerifyLog(loggerMock, LogLevel.Debug, Times.Once(), message => message.Contains(nameof(TestLoggingTypedRequest)));
        VerifyLog(loggerMock, LogLevel.Information, Times.Once(),
            message => message.Contains(nameof(TestLoggingTypedRequest)) && message.Contains("succeeded"));
        VerifyLog(loggerMock, LogLevel.Warning, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public void ShouldLogWarningAndRethrowWhenValidationExceptionIsThrown()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>>>> loggerMock =
            CreateLoggerMock<TestLoggingTypedRequest, Result<string>>();
        RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>> behaviour = new(loggerMock.Object);
        ValidationException expectedException = new("NAME_REQUIRED");

        // When
        ValidationException? thrown = Assert.ThrowsAsync<ValidationException>(async () =>
            await behaviour.Handle(
                new TestLoggingTypedRequest(),
                _ => Task.FromException<Result<string>>(expectedException),
                CancellationToken.None));

        // Then
        Assert.That(thrown, Is.SameAs(expectedException));

        VerifyLog(loggerMock, LogLevel.Warning, Times.Once(),
            message => message.Contains(nameof(TestLoggingTypedRequest)) && message.Contains("NAME_REQUIRED"),
            expectedException);
        VerifyLog(loggerMock, LogLevel.Information, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public void ShouldLogWarningAndRethrowWhenUnauthorizedExceptionIsThrown()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>>>> loggerMock =
            CreateLoggerMock<TestLoggingTypedRequest, Result<string>>();
        RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>> behaviour = new(loggerMock.Object);
        UnauthorizedException expectedException = new();

        // When
        UnauthorizedException? thrown = Assert.ThrowsAsync<UnauthorizedException>(async () =>
            await behaviour.Handle(
                new TestLoggingTypedRequest(),
                _ => Task.FromException<Result<string>>(expectedException),
                CancellationToken.None));

        // Then
        Assert.That(thrown, Is.SameAs(expectedException));

        VerifyLog(loggerMock, LogLevel.Warning, Times.Once(),
            message => message.Contains(nameof(TestLoggingTypedRequest)) && message.Contains("rejected"),
            expectedException);
        VerifyLog(loggerMock, LogLevel.Information, Times.Never());
        VerifyLog(loggerMock, LogLevel.Error, Times.Never());
    }

    [Test]
    public void ShouldLogErrorAndRethrowWhenUnexpectedExceptionIsThrown()
    {
        // Given
        Mock<ILogger<RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>>>> loggerMock =
            CreateLoggerMock<TestLoggingTypedRequest, Result<string>>();
        RequestLoggingBehaviour<TestLoggingTypedRequest, Result<string>> behaviour = new(loggerMock.Object);
        InvalidOperationException expectedException = new("Unexpected pipeline failure");

        // When
        InvalidOperationException? thrown = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await behaviour.Handle(
                new TestLoggingTypedRequest(),
                _ => Task.FromException<Result<string>>(expectedException),
                CancellationToken.None));

        // Then
        Assert.That(thrown, Is.SameAs(expectedException));

        VerifyLog(loggerMock, LogLevel.Error, Times.Once(),
            message => message.Contains(nameof(TestLoggingTypedRequest)) && message.Contains("Unhandled exception"),
            expectedException);
        VerifyLog(loggerMock, LogLevel.Warning, Times.Never());
        VerifyLog(loggerMock, LogLevel.Information, Times.Never());
    }

    private static Mock<ILogger<RequestLoggingBehaviour<TRequest, TResponse>>> CreateLoggerMock<TRequest, TResponse>()
        where TRequest : notnull
    {
        Mock<ILogger<RequestLoggingBehaviour<TRequest, TResponse>>> loggerMock = new();
        loggerMock.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        return loggerMock;
    }

    private static void VerifyLog<TRequest, TResponse>(
        Mock<ILogger<RequestLoggingBehaviour<TRequest, TResponse>>> loggerMock,
        LogLevel level,
        Times times,
        Func<string, bool>? messagePredicate = null,
        Exception? expectedException = null)
        where TRequest : notnull
    {
        loggerMock.Verify(
            x => x.Log(
                level,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => messagePredicate == null || messagePredicate(v.ToString() ?? string.Empty)),
                It.Is<Exception?>(ex => ReferenceEquals(ex, expectedException)),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }
}
