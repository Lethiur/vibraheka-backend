using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddRecording;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddRecording;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminAddRecordingCommandHandlerTest : GenericAdminAddRecordingTest
{
    [Test]
    [DisplayName("Should register recording atomically before generating its upload URL")]
    public async Task ShouldRegisterRecordingBeforeGeneratingUploadUrl()
    {
        // Given: recording registration succeeds and storage returns a pre-signed URL.
        AdminAddRecordingCommand command = BuildValidCommand();
        string expectedUploadUrl = "https://bucket.s3.amazonaws.com/recordings/id/file.mp4?X-Amz-Signature=abc";
        RecordingEntity? capturedRecording = null;
        SellableItemRegistrationRequest? capturedRequest = null;

        RecordingWritePortMock
            .Setup(port => port.CreateRecording(It.IsAny<RecordingEntity>()))
            .Callback<RecordingEntity>(recording => capturedRecording = recording)
            .Returns(RecordingWriteOperationMock.Object);
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .Callback<SellableItemRegistrationRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(Result.Success(Unit.Value));
        StoragePortMock
            .Setup(port => port.GetUploadUrlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(expectedUploadUrl));

        // When: the handler processes the command.
        Result<AddRecordingResult> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the entity, sellable and price are registered together before the upload URL is returned.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.RecordingId, Is.Not.Null.And.Not.Empty,
            $"Expected a recording ID but got '{result.Value.RecordingId}'");
        Assert.That(result.Value.UploadUrl, Is.EqualTo(expectedUploadUrl),
            $"Expected URL '{expectedUploadUrl}' but got '{result.Value.UploadUrl}'");
        Assert.That(capturedRecording, Is.Not.Null, "Expected the recording write operation to receive the entity");
        Assert.That(capturedRequest, Is.Not.Null, "Expected the common registration service to receive a request");
        Assert.That(capturedRequest!.GatewayProduct, Is.SameAs(capturedRecording));
        Assert.That(capturedRequest.ReferenceId, Is.EqualTo(result.Value.RecordingId));
        Assert.That(capturedRequest.ProductType, Is.EqualTo(ProductType.DigitalRecording));
        Assert.That(capturedRequest.Type, Is.EqualTo(SellableItemType.Product));
        Assert.That(capturedRequest.Kind, Is.EqualTo(PriceKind.OneTime));
        Assert.That(capturedRequest.Price, Is.EqualTo(new Money(command.Price, command.CurrencyCode)));
        Assert.That(capturedRequest.Interval, Is.Null);
        Assert.That(capturedRequest.AdditionalWriteOperations, Has.Count.EqualTo(1));
        Assert.That(capturedRequest.AdditionalWriteOperations, Contains.Item(RecordingWriteOperationMock.Object));

        RecordingWritePortMock.Verify(
            port => port.CreateRecording(
                It.Is<RecordingEntity>(recording =>
                    recording.RecordingID == result.Value.RecordingId &&
                    recording.Name == command.Name &&
                    recording.Description == command.Description &&
                    recording.RecordingType == command.Type &&
                    recording.Tier == command.Tier &&
                    recording.IsActive)),
            Times.Once);
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(request =>
                    request.GatewayProduct.ID == result.Value.RecordingId &&
                    request.ReferenceId == result.Value.RecordingId &&
                    request.ProductType == ProductType.DigitalRecording &&
                    request.Kind == PriceKind.OneTime &&
                    request.AdditionalWriteOperations != null &&
                    request.AdditionalWriteOperations.Contains(RecordingWriteOperationMock.Object)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);
        StoragePortMock.Verify(
            port => port.GetUploadUrlAsync(
                It.Is<string>(key => key == result.Value.RecordingId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);

        RecordingWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
        StoragePortMock.VerifyNoOtherCalls();
        RecordingWriteOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should not generate an upload URL when atomic recording registration fails")]
    public async Task ShouldNotGenerateUploadUrlWhenRegistrationFails()
    {
        // Given: the common registration transaction fails.
        AdminAddRecordingCommand command = BuildValidCommand();
        string expectedError = CatalogErrors.FailedToCreateProduct;
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(expectedError));

        // When: the handler processes the command.
        Result<AddRecordingResult> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the registration error is returned and no URL is requested.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with recording ID '{(result.IsSuccess ? result.Value.RecordingId : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error '{expectedError}' but got '{result.Error}'");
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(request =>
                    request.ProductType == ProductType.DigitalRecording &&
                    request.AdditionalWriteOperations != null &&
                    request.AdditionalWriteOperations.Contains(RecordingWriteOperationMock.Object)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);
        StoragePortMock.Verify(
            port => port.GetUploadUrlAsync(
                It.Is<string>(key => !string.IsNullOrWhiteSpace(key)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never);

        RecordingWritePortMock.Verify(
            port => port.CreateRecording(It.Is<RecordingEntity>(recording => recording.Name == command.Name)),
            Times.Once);
        RecordingWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
        StoragePortMock.VerifyNoOtherCalls();
        RecordingWriteOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return upload URL error after atomic recording registration succeeds")]
    public async Task ShouldReturnFailureWhenUploadUrlGenerationFails()
    {
        // Given: registration succeeds but storage cannot produce an upload URL.
        AdminAddRecordingCommand command = BuildValidCommand();
        string expectedError = RecordingErrors.UrlGenerationFailed;
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));
        StoragePortMock
            .Setup(port => port.GetUploadUrlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<string>(expectedError));

        // When: the handler processes the command.
        Result<AddRecordingResult> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the upload error is returned after registration completes.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with URL '{(result.IsSuccess ? result.Value.UploadUrl : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error '{expectedError}' but got '{result.Error}'");
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(request =>
                    request.Kind == PriceKind.OneTime &&
                    request.ProductType == ProductType.DigitalRecording),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);
        StoragePortMock.Verify(
            port => port.GetUploadUrlAsync(
                It.Is<string>(key => !string.IsNullOrWhiteSpace(key)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);

        RecordingWritePortMock.Verify(
            port => port.CreateRecording(It.Is<RecordingEntity>(recording => recording.Name == command.Name)),
            Times.Once);
        RecordingWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
        StoragePortMock.VerifyNoOtherCalls();
        RecordingWriteOperationMock.VerifyNoOtherCalls();
    }
}
