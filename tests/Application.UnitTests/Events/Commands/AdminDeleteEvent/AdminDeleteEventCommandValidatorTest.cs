using System.ComponentModel;
using FluentValidation.Results;
using NUnit.Framework;
using VibraHeka.Application.Events.Commands.AdminDeleteEvent;
using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminDeleteEvent;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminDeleteEventCommandValidatorTest
{
    private AdminDeleteEventCommandValidator _validator = default!;

    [SetUp]
    public void SetUp()
    {
        _validator = new AdminDeleteEventCommandValidator();
    }

    [Test]
    [DisplayName("Should pass validation when EventId is a valid non-empty GUID")]
    public void ShouldPassWhenEventIdIsValidGuid()
    {
        ValidationResult result = _validator.Validate(new AdminDeleteEventCommand(Guid.NewGuid().ToString()));
        Assert.That(result.IsValid, Is.True);
    }

    [TestCase("")]
    [TestCase("not-a-guid")]
    [TestCase("00000000-0000-0000-0000-000000000000")]
    [DisplayName("Should fail validation with EV-004 when EventId is empty or invalid")]
    public void ShouldFailWhenEventIdIsInvalid(string invalidId)
    {
        ValidationResult result = _validator.Validate(new AdminDeleteEventCommand(invalidId));
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Any(e => e.ErrorMessage == EventErrors.InvalidEventId), Is.True);
    }
}
