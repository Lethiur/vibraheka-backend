using FluentValidation;
using MediatR;
using NUnit.Framework;
using VibraHeka.Application.Common.Behaviours;

namespace VibraHeka.Application.UnitTests.Common.Behaviours;

public record TestValidationRequest(string Name) : IRequest<string>;

public class TestValidationRequestValidator : AbstractValidator<TestValidationRequest>
{
    public TestValidationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("US-006");
        RuleFor(x => x.Name).MinimumLength(3).WithMessage("US-001");
    }
}

[TestFixture]
public class ValidationBehaviourTest
{
    [Test]
    public async Task ShouldCallNextWhenNoValidatorsAreRegistered()
    {
        // Given
        ValidationBehaviour<TestValidationRequest, string> behaviour = new([]);
        TestValidationRequest request = new("any");

        // When
        string result = await behaviour.Handle(request, _ => Task.FromResult("ok"), CancellationToken.None);

        // Then
        Assert.That(result, Is.EqualTo("ok"));
    }

    [Test]
    public void ShouldThrowValidationExceptionWhenValidationFails()
    {
        // Given
        ValidationBehaviour<TestValidationRequest, string> behaviour = new([new TestValidationRequestValidator()]);
        TestValidationRequest request = new(string.Empty);

        // When
        void Action() => behaviour.Handle(request, _ => Task.FromResult("ok"), CancellationToken.None).GetAwaiter().GetResult();

        // Then
        ValidationException ex = Assert.Throws<ValidationException>(Action)!;
        Assert.That(ex.Errors.Select(error => error.ErrorMessage),
            Is.EqualTo(new[] { "US-006", "US-001" }),
            $"Expected validation codes to be preserved but got '{string.Join(", ", ex.Errors.Select(error => error.ErrorMessage))}'");
    }
}
