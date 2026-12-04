using CSharpFunctionalExtensions;
using NUnit.Framework;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Application.Common.Extensions.Results;

namespace VibraHeka.Application.UnitTests.Common;

[TestFixture]
public class ResultExtensionsTest
{
    [Test]
    public async Task ShouldReturnGenericErrorWhenCompensationThrows()
    {
        // Given
        Task<Result<string>> result = Task.FromResult(Result.Failure<string>("COMPENSATION_REQUIRED"));
        Func<string, string> compensation = _ => throw new InvalidOperationException("sensitive details");

        // When
        Result<string> compensated = await result.OnFailureCompensateWhen(_ => true, compensation);

        // Then
        Assert.That(compensated.IsFailure, Is.True, "Expected failure after compensation throws.");
        Assert.That(compensated.Error, Is.EqualTo(AppErrors.GenericError),
            $"Expected '{AppErrors.GenericError}' but got '{compensated.Error}'");
    }
}
