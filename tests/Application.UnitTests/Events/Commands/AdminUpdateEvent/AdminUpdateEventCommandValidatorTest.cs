using System.ComponentModel;
using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Events.Commands.AdminUpdateEvent;
using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminUpdateEvent;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateEventCommandValidatorTest
{
    private AdminUpdateEventCommandValidator _validator = default!;

    [SetUp]
    public void SetUp() => _validator = new AdminUpdateEventCommandValidator();

    [TestCase("Europe/Madrid")]
    [TestCase("UTC")]
    [DisplayName("Should pass validation for valid event update command and valid timezones")]
    public void ShouldPassForValidCommand(string timezone)
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            timezone);

        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    [DisplayName("Should fail when EventId is empty GUID")]
    public void ShouldFailWhenEventIdIsEmptyGuid()
    {
        AdminUpdateEventCommand command = new(
            Guid.Empty.ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            "Europe/Madrid");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventId)
            .WithErrorMessage(EventErrors.InvalidEventId);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when EventName is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenEventNameIsInvalid(string name)
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            name,
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            "Europe/Madrid");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventName)
            .WithErrorMessage(EventErrors.InvalidEventName);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when EventDescription is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenEventDescriptionIsInvalid(string description)
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            description,
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            "Europe/Madrid");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventDescription)
            .WithErrorMessage(EventErrors.InvalidEventDescription);
    }

    [Test]
    [DisplayName("Should fail when EventDate is default")]
    public void ShouldFailWhenEventDateIsDefault()
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            default,
            60,
            "Europe/Madrid");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventDate)
            .WithErrorMessage(EventErrors.InvalidEventDate);
    }

    [TestCase(0)]
    [TestCase(-15)]
    [DisplayName("Should fail when Duration is less than or equal to 0")]
    public void ShouldFailWhenDurationIsNotPositive(int duration)
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            duration,
            "Europe/Madrid");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Duration)
            .WithErrorMessage(EventErrors.InvalidEventDuration);
    }

    [TestCase("")]
    [DisplayName("Should fail when EventTimezone is empty")]
    public void ShouldFailWhenEventTimezoneIsEmpty(string timezone)
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            timezone);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventTimezone)
            .WithErrorMessage(EventErrors.InvalidEventTimezone);
    }

    [Test]
    [DisplayName("Should fail when EventTimezone exceeds 100 chars")]
    public void ShouldFailWhenEventTimezoneIsTooLong()
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            new string('a', 101));

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventTimezone)
            .WithErrorMessage(EventErrors.InvalidEventTimezone);
    }

    [Test]
    [DisplayName("Should fail with EV-009 when EventTimezone is not a recognized system timezone")]
    public void ShouldFailWhenEventTimezoneIsInvalid()
    {
        AdminUpdateEventCommand command = new(
            Guid.NewGuid().ToString(),
            "Taller de Sonido",
            "Descripcion valida del taller",
            DateTimeOffset.UtcNow.AddDays(3),
            60,
            "Invalid/Timezone");

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.EventTimezone)
            .WithErrorMessage(EventErrors.InvalidEventTimezone);
    }
}
