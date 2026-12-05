using System.Net;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using Moq;
using VibraHeka.Domain.Exceptions;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.S3.EmailTemplateStorageRepositoryTest;

public class SaveTemplateTest : GenericEmailTemplateStorageRepositoryTest
{
    [Test]
    [Description("Given a valid template stream, when saving the template, then it should stream directly to S3 and return success")]
    public async Task ShouldStreamTemplateDirectlyAndReturnSuccessWhenSaveTemplateIsCalled()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        string expectedContent = """{"template":"Hello","subject":"World"}""";
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expectedContent);
        using MemoryStream templateStream = new(expectedBytes);
        PutObjectRequest? capturedRequest = null;

        CancellationToken cancellationToken = CancellationToken.None;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, templateStream, cancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(templateStream.CanRead, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.BucketName, Is.EqualTo(Options.EmailTemplatesBucketName));
        Assert.That(capturedRequest.Key, Is.EqualTo($"{templateId}/template.json"));
        Assert.That(capturedRequest.AutoCloseStream, Is.False);
        Assert.That(capturedRequest.ContentType, Is.EqualTo("application/json"));
        Assert.That(capturedRequest.InputStream, Is.SameAs(templateStream));

        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken),
            Times.Once);
    }

    [Test]
    [Description("Given a seekable template stream with non-zero position, when saving the template, then PutObjectAsync should receive stream at position 0")]
    public async Task ShouldResetStreamPositionToZeroBeforeUploadingWhenStreamPositionIsNonZero()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        byte[] expectedBytes = Encoding.UTF8.GetBytes("""{"template":"Offset"}""");
        using MemoryStream templateStream = new(expectedBytes);
        templateStream.Position = 5;

        long? capturedPosition = null;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) =>
            {
                capturedPosition = request.InputStream.Position;
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, templateStream, TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedPosition, Is.EqualTo(0));
        Assert.That(templateStream.CanRead, Is.True);
    }

    [Test]
    [Description("Given a non-seekable readable template stream, when saving the template, then it should upload without throwing NotSupportedException")]
    public async Task ShouldUploadWithoutNotSupportedExceptionWhenStreamIsNotSeekable()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        byte[] payload = Encoding.UTF8.GetBytes("""{"template":"NonSeekable"}""");
        using NonSeekableReadableStream templateStream = new(payload);
        PutObjectRequest? capturedRequest = null;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, templateStream, TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.AutoCloseStream, Is.False);
        Assert.That(capturedRequest.InputStream, Is.SameAs(templateStream));
        Assert.That(templateStream.CanRead, Is.True);
    }

    [TestCase("../evil.png")]
    [TestCase("a\\b.png")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("/")]
    [Description("Given an invalid template ID, when saving the template, then it should fail with InvalidTemplateId and never call PutObjectAsync")]
    public async Task ShouldReturnInvalidTemplateIdFailureWhenTemplateIdIsInvalid(string invalidTemplateId)
    {
        // Given
        using MemoryStream templateStream = new(Encoding.UTF8.GetBytes("{}"));

        // When
        Result<string> result = await Repository.SaveTemplate(invalidTemplateId, templateStream, TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.InvalidTemplateId),
            $"Expected '{EmailTemplateErrors.InvalidTemplateId}' but got '{result.Error}'");
        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    [Description("Given a null stream, when saving the template, then it should fail with Invalid stream and never call PutObjectAsync")]
    public async Task ShouldReturnFailureWhenStreamIsNull()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, null!, TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.InvalidTemplateContent),
            $"Expected '{EmailTemplateErrors.InvalidTemplateContent}' after mapping IFM-003, but got '{result.Error}'");
        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    [Description("Given PutObjectAsync returns InternalServerError, when saving the template, then it should return a failure result")]
    public async Task ShouldReturnFailureWhenPutObjectReturnsInternalServerError()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using MemoryStream templateStream = new(Encoding.UTF8.GetBytes("{}"));

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.InternalServerError });

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, templateStream, TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True, $"Expected failure but got success: '{result.IsSuccess}'");
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.StorageOperationFailed),
            $"Expected '{EmailTemplateErrors.StorageOperationFailed}' but got '{result.Error}'");
    }

    [Test]
    [Description("Given PutObjectAsync throws an S3 exception, when saving the template, then it should map IFM-006 to ET-011")]
    public async Task ShouldMapS3OperationFailureToEmailTemplateStorageError()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using MemoryStream templateStream = new(Encoding.UTF8.GetBytes("{}"));

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .ThrowsAsync(new AmazonS3Exception("sensitive AWS details")
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        // When
        Result<string> result = await Repository.SaveTemplate(templateId, templateStream, TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True, $"Expected failure but got success: '{result.IsSuccess}'");
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.StorageOperationFailed),
            $"Expected '{EmailTemplateErrors.StorageOperationFailed}' after mapping IFM-006, but got '{result.Error}'");
        ClientMock.Verify(
            c => c.PutObjectAsync(
                It.Is<PutObjectRequest>(request => request.BucketName == Options.EmailTemplatesBucketName),
                TestCancellationToken),
            Times.Once);
        ClientMock.VerifyNoOtherCalls();
    }

    [Test]
    [Description("Given a repository upload failure, when saving the template, then it should propagate the exception")]
    public void ShouldThrowWhenUploadAsyncThrows()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        string content = """{"template":"Hello"}""";
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        using MemoryStream templateStream = new(bytes);

        CancellationToken cancellationToken = CancellationToken.None;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken))
            .ThrowsAsync(new IOException("Upload failed"));

        // When / Then
        Assert.That(
            async () => await Repository.SaveTemplate(templateId, templateStream, cancellationToken),
            Throws.TypeOf<IOException>());
    }

    private sealed class NonSeekableReadableStream(byte[] content) : Stream
    {
        private readonly MemoryStream _inner = new(content);

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
