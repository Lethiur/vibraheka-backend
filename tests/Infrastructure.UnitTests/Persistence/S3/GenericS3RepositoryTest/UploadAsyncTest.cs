using System.ComponentModel;
using System.Net;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using Moq;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.S3;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.S3.GenericS3RepositoryTest;

[TestFixture]
public sealed class UploadAsyncTest
{
    [Test]
    [DisplayName("Should expose IFM-004 when the S3 upload returns a non-success status")]
    public async Task ShouldReturnUploadFailedWhenPutObjectReturnsNonSuccessStatus()
    {
        // Given
        Mock<IAmazonS3> clientMock = new(MockBehavior.Loose);
        clientMock
            .Setup(client => client.Config)
            .Returns(new AmazonS3Config { RegionEndpoint = RegionEndpoint.USEast1 });
        clientMock
            .Setup(client => client.PutObjectAsync(It.IsAny<PutObjectRequest>(), CancellationToken.None))
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.InternalServerError });
        TestableGenericS3Repository repository = new(clientMock.Object);
        using MemoryStream stream = new([1, 2, 3]);

        // When
        Result<string> result = await repository.Upload(stream, "file.txt", "path");

        // Then
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success: '{result.IsSuccess}'");
        Assert.That(result.Error, Is.EqualTo(InfrastructureFileManagementErrors.UploadFailed),
            $"Expected '{InfrastructureFileManagementErrors.UploadFailed}' but got '{result.Error}'");
        clientMock.Verify(
            client => client.PutObjectAsync(
                It.Is<PutObjectRequest>(request =>
                    request.BucketName == "unit-test-bucket" &&
                    request.Key == "path/file.txt"),
                CancellationToken.None),
            Times.Once);
        clientMock.VerifyNoOtherCalls();
    }

    private sealed class TestableGenericS3Repository(IAmazonS3 client)
        : GenericS3Repository(client, "unit-test-bucket")
    {
        public Task<Result<string>> Upload(
            Stream stream,
            string fileName,
            string uploadPath)
            => UploadAsync(stream, fileName, uploadPath, CancellationToken.None);
    }
}
