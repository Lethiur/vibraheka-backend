using System.ComponentModel;
using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateRecording;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateRecordingCommandValidatorTest
{
    private AdminUpdateRecordingCommandValidator _validator = default!;

    [SetUp]
    public void SetUp() => _validator = new AdminUpdateRecordingCommandValidator();

    [Test]
    [DisplayName("Should pass validation for valid command")]
    public void ShouldPassForValidCommand()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            "Recording Name",
            "Valid recording description",
            RecordingType.Masterclass,
            RecordingTier.Premium);

        TestValidationResult<AdminUpdateRecordingCommand> result = _validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    [DisplayName("Should fail when RecordingId is empty GUID")]
    public void ShouldFailWhenRecordingIdIsEmptyGuid()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.Empty.ToString(),
            "Recording Name",
            "Valid recording description",
            RecordingType.Masterclass,
            RecordingTier.Premium);

        TestValidationResult<AdminUpdateRecordingCommand> result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.RecordingId).WithErrorMessage(RecordingErrors.InvalidRecordingId);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when Name is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenNameIsTooShortOrEmpty(string name)
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            name,
            "Valid recording description",
            RecordingType.Masterclass,
            RecordingTier.Premium);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage(RecordingErrors.InvalidName);
    }

    [Test]
    [DisplayName("Should fail when Name exceeds 200 chars")]
    public void ShouldFailWhenNameIsTooLong()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            new string('a', 201),
            "Valid recording description",
            RecordingType.Masterclass,
            RecordingTier.Premium);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage(RecordingErrors.InvalidName);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when Description is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenDescriptionIsTooShortOrEmpty(string description)
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            "Recording Name",
            description,
            RecordingType.Masterclass,
            RecordingTier.Premium);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage(RecordingErrors.InvalidDescription);
    }

    [Test]
    [DisplayName("Should fail when Description exceeds 2000 chars")]
    public void ShouldFailWhenDescriptionIsTooLong()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            "Recording Name",
            new string('a', 2001),
            RecordingType.Masterclass,
            RecordingTier.Premium);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage(RecordingErrors.InvalidDescription);
    }

    [Test]
    [DisplayName("Should fail when Type enum value is invalid")]
    public void ShouldFailWhenTypeIsInvalid()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            "Recording Name",
            "Valid recording description",
            (RecordingType)999,
            RecordingTier.Premium);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Type)
            .WithErrorMessage(RecordingErrors.InvalidType);
    }

    [Test]
    [DisplayName("Should fail when Tier enum value is invalid")]
    public void ShouldFailWhenTierIsInvalid()
    {
        AdminUpdateRecordingCommand command = new(
            Guid.NewGuid().ToString(),
            "Recording Name",
            "Valid recording description",
            RecordingType.Masterclass,
            (RecordingTier)999);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Tier)
            .WithErrorMessage(RecordingErrors.InvalidTier);
    }
}
