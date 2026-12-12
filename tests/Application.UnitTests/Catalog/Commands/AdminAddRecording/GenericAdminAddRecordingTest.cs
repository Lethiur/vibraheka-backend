using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddRecording;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddRecording;

public abstract class GenericAdminAddRecordingTest
{
    protected Mock<IRecordingStoragePort> StoragePortMock = default!;
    protected Mock<IRecordingWritePort> RecordingWritePortMock = default!;
    protected Mock<ISellableItemRegistrationService> RegistrationServiceMock = default!;
    protected Mock<ITransactionalWriteOperation> RecordingWriteOperationMock = default!;
    protected Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    protected Mock<ILogger<AdminAddRecordingCommandHandler>> LoggerMock = default!;
    protected AdminAddRecordingCommandHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        StoragePortMock = new Mock<IRecordingStoragePort>();
        RecordingWritePortMock = new Mock<IRecordingWritePort>();
        RegistrationServiceMock = new Mock<ISellableItemRegistrationService>();
        RecordingWriteOperationMock = new Mock<ITransactionalWriteOperation>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        LoggerMock = new Mock<ILogger<AdminAddRecordingCommandHandler>>();

        CurrentUserServiceMock
            .Setup(x => x.UserId)
            .Returns("admin-user-id");
        RecordingWritePortMock
            .Setup(port => port.CreateRecording(It.IsAny<RecordingEntity>()))
            .Returns(RecordingWriteOperationMock.Object);

        Handler = new AdminAddRecordingCommandHandler(
            StoragePortMock.Object,
            RecordingWritePortMock.Object,
            RegistrationServiceMock.Object,
            CurrentUserServiceMock.Object,
            LoggerMock.Object);
    }

    protected static AdminAddRecordingCommand BuildValidCommand() =>
        AdminAddRecordingCommandBuilder.BuildValid();

    protected static RecordingEntity BuildValidEntity(string recordingId, string storageKey) =>
        new()
        {
            ID = recordingId,
            Name = "Sesion de meditacion",
            Description = "Descripcion de la sesion de meditacion guiada",
            RecordingType = RecordingType.Meditacion,
            Tier = RecordingTier.Free,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = "admin-user-id",
        };
}

