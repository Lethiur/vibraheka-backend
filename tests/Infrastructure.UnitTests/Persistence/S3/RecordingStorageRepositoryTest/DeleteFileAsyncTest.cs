using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.S3.RecordingStorageRepositoryTest;

[TestFixture]
public sealed class DeleteFileAsyncTest : GenericRecordingStorageRepositoryTest
{
    [Test]
    public async Task ShouldMapS3FailureToRecordingDeleteError()
    {
        // Given
        string storageKey = "recordings/recording-id/audio.mp3";
        ClientMock
            .Setup(client => client.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("sensitive S3 details")
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        // When
        Result result = await Repository.DeleteFileAsync(storageKey, CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True, "Expected delete failure after the S3 request failed.");
        Assert.That(result.Error, Is.EqualTo(RecordingErrors.DeleteFailed),
            $"Expected '{RecordingErrors.DeleteFailed}' but got '{result.Error}'");
        ClientMock.Verify(
            client => client.DeleteObjectAsync(
                It.Is<DeleteObjectRequest>(request => request.Key == storageKey),
                CancellationToken.None),
            Times.Once);
        ClientMock.VerifyNoOtherCalls();
    }
}
