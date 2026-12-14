using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateRecording;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateRecordingCommandHandlerTest
{
    private Mock<IRecordingRegistryPort> RegistryPortMock = default!;
    private Mock<IRecordingWritePort> RecordingWritePortMock = default!;
    private Mock<ISyncCatalogProductUpdateUseCase> SyncCatalogProductUpdateUseCaseMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateRecordingCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        RegistryPortMock = new Mock<IRecordingRegistryPort>();
        RecordingWritePortMock = new Mock<IRecordingWritePort>();
        SyncCatalogProductUpdateUseCaseMock = new Mock<ISyncCatalogProductUpdateUseCase>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-1");

        Handler = new AdminUpdateRecordingCommandHandler(
            RegistryPortMock.Object,
            RecordingWritePortMock.Object,
            SyncCatalogProductUpdateUseCaseMock.Object,
            CurrentUserServiceMock.Object,
            Mock.Of<ILogger<AdminUpdateRecordingCommandHandler>>());
    }

    [Test]
    [DisplayName("Should coordinate the updated recording and catalog product")]
    public async Task ShouldCoordinateUpdatedRecordingAndCatalogProduct()
    {
        // Given: an existing recording and its transactional write operation.
        string recordingId = Guid.NewGuid().ToString();
        RecordingEntity existing = new()
        {
            RecordingID = recordingId,
            Name = "Old name",
            Description = "Old description"
        };
        Mock<VibraHeka.Application.Abstractions.Transactions.ITransactionalWriteOperation> writeOperationMock = new();
        RegistryPortMock
            .Setup(port => port.GetByIdAsync(recordingId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        RecordingWritePortMock
            .Setup(port => port.UpdateRecording(existing))
            .Returns(writeOperationMock.Object);
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the recording update is handled.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateRecordingCommand(
                recordingId, "  New name  ", "  New description  ", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        // Then: the updated aggregate and its typed product reference are sent to the coordinator.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        RecordingWritePortMock.Verify(port => port.UpdateRecording(
            It.Is<RecordingEntity>(recording =>
                recording.RecordingID == recordingId &&
                recording.Name == "New name" &&
                recording.Description == "New description" &&
                recording.RecordingType == RecordingType.Taller &&
                recording.Tier == RecordingTier.Premium &&
                recording.LastModifiedBy == "admin-user-1")),
            Times.Once);
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.DigitalRecording, recordingId) &&
                request.CurrentProduct.Name == "Old name" &&
                request.CurrentProduct.Description == "Old description" &&
                request.UpdatedProduct.Name == "New name" &&
                request.UpdatedProduct.Description == "New description" &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object) &&
                request.PersistenceFailureError == RecordingErrors.PersistenceFailed),
            CancellationToken.None),
            Times.Once);
        RegistryPortMock.Verify(port => port.GetByIdAsync(recordingId, CancellationToken.None), Times.Once);
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        RegistryPortMock.VerifyNoOtherCalls();
        RecordingWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return not found without coordinating a missing recording")]
    public async Task ShouldReturnNotFoundWithoutCoordinatingMissingRecording()
    {
        // Given: the recording registry cannot find the requested recording.
        string recordingId = Guid.NewGuid().ToString();
        RegistryPortMock
            .Setup(port => port.GetByIdAsync(recordingId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<RecordingEntity>(RecordingErrors.NotFound));

        // When: the update is handled.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateRecordingCommand(
                recordingId, "New name", "New description", RecordingType.Taller, RecordingTier.Premium),
            CancellationToken.None);

        // Then: the registry error is returned and no coordinated write is started.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(RecordingErrors.NotFound),
            $"Expected '{RecordingErrors.NotFound}' but got '{result.Error}'");
        RegistryPortMock.Verify(port => port.GetByIdAsync(recordingId, CancellationToken.None), Times.Once);
        RecordingWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        RegistryPortMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
