using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Application.Users.Commands.ConfirmPasswordRecovery;

namespace VibraHeka.Application.UnitTests.Users.Commands.ConfirmPasswordRecovery;

[TestFixture]
public class ConfirmPasswordRecoveryCommandValidatorTest
{
    private ConfirmPasswordRecoveryCommandValidator _validator = default!;

    [SetUp]
    public void SetUp()
    {
        _validator = new ConfirmPasswordRecoveryCommandValidator();
    }

    [Test]
    public void ShouldReturnGenericErrorWhenEncryptedTokenIsInvalid()
    {
        // Given: a recovery command without an encrypted token.
        ConfirmPasswordRecoveryCommand command = new("", "Password123!", "Password123!");

        // When: validating the command.
        TestValidationResult<ConfirmPasswordRecoveryCommand> result = _validator.TestValidate(command);

        // Then: the validation error must not reveal token details.
        result.ShouldHaveValidationErrorFor(x => x.EncryptedToken)
            .WithErrorMessage(AppErrors.GenericError);
    }

    [TestCase("")]
    [TestCase("short")]
    public void ShouldReturnGenericErrorWhenNewPasswordIsEmptyOrTooShort(string newPassword)
    {
        // Given: a recovery command with an empty or too-short password.
        ConfirmPasswordRecoveryCommand command = new(
            "v1.encrypted-token",
            newPassword,
            newPassword);

        // When: validating the command.
        TestValidationResult<ConfirmPasswordRecoveryCommand> result = _validator.TestValidate(command);

        // Then: password validation must expose only the generic error.
        result.ShouldHaveValidationErrorFor(x => x.NewPassword)
            .WithErrorMessage(AppErrors.GenericError);
    }

    [Test]
    public void ShouldReturnGenericErrorWhenPasswordsDoNotMatch()
    {
        // Given: a recovery command with different password values.
        ConfirmPasswordRecoveryCommand command = new(
            "v1.encrypted-token",
            "Password123!",
            "Different123!");

        // When: validating the command.
        TestValidationResult<ConfirmPasswordRecoveryCommand> result = _validator.TestValidate(command);

        // Then: the validation error must not reveal password policy details.
        result.ShouldHaveValidationErrorFor(x => x.NewPasswordConfirmation)
            .WithErrorMessage(AppErrors.GenericError);
    }

    [Test]
    public void ShouldPassWhenCommandIsValid()
    {
        // Given: a valid recovery command.
        ConfirmPasswordRecoveryCommand command = new(
            "v1.encrypted-token",
            "Password123!",
            "Password123!");

        // When: validating the command.
        TestValidationResult<ConfirmPasswordRecoveryCommand> result = _validator.TestValidate(command);

        // Then: no validation errors are returned.
        result.ShouldNotHaveAnyValidationErrors();
    }
}
