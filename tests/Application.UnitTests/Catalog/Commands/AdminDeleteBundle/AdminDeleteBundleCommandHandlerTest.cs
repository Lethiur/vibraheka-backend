using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminDeleteBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminDeleteBundleCommandHandlerTest
{
    private Mock<IBundleRegistryPort> BundleRegistryMock = default!;
    private AdminDeleteBundleCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        BundleRegistryMock = new Mock<IBundleRegistryPort>();
        Handler = new AdminDeleteBundleCommandHandler(
            BundleRegistryMock.Object,
            Mock.Of<ILogger<AdminDeleteBundleCommandHandler>>());
    }

    [Test]
    [DisplayName("Should verify existence and delete an existing bundle")]
    public async Task ShouldDeleteExistingBundle()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new() { BundleID = bundleId, Name = "Bundle to delete" };

        BundleRegistryMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        BundleRegistryMock
            .Setup(port => port.DeleteAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await Handler.Handle(new AdminDeleteBundleCommand(bundleId), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        BundleRegistryMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryMock.Verify(port => port.DeleteAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject empty or invalid GUID bundleId with CAT-008 without querying registry")]
    public async Task ShouldRejectInvalidOrEmptyGuidWithoutQueryingRegistry()
    {
        foreach (string invalidId in new[] { "", "not-a-guid", Guid.Empty.ToString() })
        {
            Result<Unit> result = await Handler.Handle(new AdminDeleteBundleCommand(invalidId), CancellationToken.None);

            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo(CatalogErrors.InvalidProductId));
        }

        BundleRegistryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-018 and never call DeleteAsync when bundle does not exist")]
    public async Task ShouldReturnNotFoundAndSkipDeleteWhenBundleDoesNotExist()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleRegistryMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<BundleEntity>(CatalogErrors.BundleNotFound));

        Result<Unit> result = await Handler.Handle(new AdminDeleteBundleCommand(bundleId), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound));
        BundleRegistryMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate error when DeleteAsync fails")]
    public async Task ShouldPropagateDeleteError()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new() { BundleID = bundleId, Name = "Bundle to delete" };

        BundleRegistryMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        BundleRegistryMock
            .Setup(port => port.DeleteAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("GPE-999"));

        Result<Unit> result = await Handler.Handle(new AdminDeleteBundleCommand(bundleId), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo("GPE-999"));
        BundleRegistryMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryMock.Verify(port => port.DeleteAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryMock.VerifyNoOtherCalls();
    }
}
