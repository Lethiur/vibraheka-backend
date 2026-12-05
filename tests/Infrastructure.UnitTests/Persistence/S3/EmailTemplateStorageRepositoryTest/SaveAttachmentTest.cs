using System.Net;
using System.Text;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using Moq;
using VibraHeka.Domain.Exceptions;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.S3.EmailTemplateStorageRepositoryTest;

public class SaveAttachmentTest : GenericEmailTemplateStorageRepositoryTest
{
    [Test]
    [Description("Given a valid attachment stream with non-zero position, when saving the attachment, then it should stream directly from position 0 without closing the stream")]
    public async Task ShouldStreamAttachmentDirectlyAndResetPositionWhenSaveAttachmentIsCalled()
    {
        // Given: a valid stream with a non-zero offset to verify direct streaming and position reset.
        string templateId = Guid.NewGuid().ToString("N");
        string attachmentName = $"{Guid.NewGuid():N}.bin";
        byte[] expectedBytes = Encoding.UTF8.GetBytes("attachment-data");
        using MemoryStream attachmentStream = new(expectedBytes);
        attachmentStream.Position = 2;

        CancellationToken cancellationToken = CancellationToken.None;
        PutObjectRequest? capturedRequest = null;
        long? capturedLength = null;
        long? capturedPosition = null;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) =>
            {
                capturedRequest = request;
                if (request.InputStream != null && request.InputStream.CanSeek)
                {
                    capturedPosition = request.InputStream.Position;
                    capturedLength = request.InputStream.Length;
                }
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When: saving the attachment.
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, attachmentName, cancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(attachmentStream.CanRead, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.BucketName, Is.EqualTo(Options.EmailTemplatesBucketName));
        Assert.That(capturedRequest.Key, Is.EqualTo($"{templateId}/attachments/{attachmentName}"));
        Assert.That(capturedRequest.AutoCloseStream, Is.False);
        Assert.That(capturedRequest.ContentType, Is.EqualTo("application/octet-stream"));
        Assert.That(capturedRequest.InputStream, Is.SameAs(attachmentStream));
        Assert.That(capturedPosition, Is.EqualTo(0));
        Assert.That(capturedLength, Is.EqualTo(expectedBytes.Length));

        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken),
            Times.Once);
    }

    [TestCase("image.png", "image/png")]
    [TestCase("video.mp4", "video/mp4")]
    [TestCase("payload.bin", "application/octet-stream")]
    [Description("Given different attachment file extensions, when saving the attachment, then PutObjectRequest should use the resolved ContentType")]
    public async Task ShouldResolveExpectedContentTypeForAttachmentExtension(string attachmentName, string expectedContentType)
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using MemoryStream attachmentStream = new(Encoding.UTF8.GetBytes("payload"));
        PutObjectRequest? capturedRequest = null;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, attachmentName, TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.ContentType, Is.EqualTo(expectedContentType));
        Assert.That(capturedRequest.AutoCloseStream, Is.False);
    }

    [Test]
    [Description("Given a non-seekable readable attachment stream, when saving the attachment, then it should upload without throwing NotSupportedException")]
    public async Task ShouldUploadWithoutNotSupportedExceptionWhenStreamIsNotSeekable()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using NonSeekableReadableStream attachmentStream = new(Encoding.UTF8.GetBytes("non-seekable"));
        PutObjectRequest? capturedRequest = null;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, "clip.png", TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.AutoCloseStream, Is.False);
        Assert.That(capturedRequest.ContentType, Is.EqualTo("image/png"));
        Assert.That(attachmentStream.CanRead, Is.True);
    }

    [TestCase("../evil.png")]
    [TestCase("a/b.png")]
    [TestCase("a\\b.png")]
    [TestCase("")]
    [Description("Given an invalid attachment name, when saving the attachment, then it should fail with InvalidAttachmentName and never call PutObjectAsync")]
    public async Task ShouldReturnInvalidAttachmentNameFailureWhenAttachmentNameIsInvalid(string invalidAttachmentName)
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using MemoryStream attachmentStream = new(Encoding.UTF8.GetBytes("data"));

        // When
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, invalidAttachmentName, TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.InvalidAttachmentName),
            $"Expected '{EmailTemplateErrors.InvalidAttachmentName}' but got '{result.Error}'");
        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    [Description("Given a null attachment stream, when saving the attachment, then it should fail with Invalid stream and never call PutObjectAsync")]
    public async Task ShouldReturnFailureWhenStreamIsNull()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");

        // When
        Result<string> result = await Repository.SaveAttachment(templateId, null!, "valid.png", TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.InvalidAttachmentContent),
            $"Expected '{EmailTemplateErrors.InvalidAttachmentContent}' after mapping IFM-003, but got '{result.Error}'");
        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    [Description("Given PutObjectAsync returns InternalServerError, when saving the attachment, then it should return a failure result")]
    public async Task ShouldReturnFailureWhenPutObjectReturnsInternalServerError()
    {
        // Given
        string templateId = Guid.NewGuid().ToString("N");
        using MemoryStream attachmentStream = new(Encoding.UTF8.GetBytes("data"));

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), TestCancellationToken))
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.InternalServerError });

        // When
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, "valid.png", TestCancellationToken);

        // Then
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success: '{result.IsSuccess}'");
        Assert.That(result.Error, Is.EqualTo(EmailTemplateErrors.StorageOperationFailed),
            $"Expected '{EmailTemplateErrors.StorageOperationFailed}' but got '{result.Error}'");
    }

    [Test]
    [Description("Given an upload failure, when saving the attachment, then it should propagate the exception")]
    public void ShouldPropagateExceptionWhenUploadThrows()
    {
        // Given: an upload exception to verify error propagation.
        string templateId = Guid.NewGuid().ToString("N");
        string attachmentName = $"{Guid.NewGuid():N}.bin";
        byte[] bytes = Encoding.UTF8.GetBytes("boom");
        using MemoryStream attachmentStream = new(bytes);

        CancellationToken cancellationToken = CancellationToken.None;

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), cancellationToken))
            .ThrowsAsync(new IOException("Upload failed"));

        // When / Then: saving should throw IOException.
        Assert.That(
            async () => await Repository.SaveAttachment(templateId, attachmentStream, attachmentName, cancellationToken),
            Throws.TypeOf<IOException>());
    }

    [Test]
    [Description("Given a stream that throws when read during upload, when saving the attachment, then it should propagate IOException without creating temp files")]
    public void ShouldPropagateIOExceptionWhenStreamReadThrowsDuringUpload()
    {
        // Given: a stream that throws on Read when PutObjectAsync consumes InputStream.
        string templateId = Guid.NewGuid().ToString("N");
        string attachmentName = $"{Guid.NewGuid():N}.bin";
        using ThrowingStream attachmentStream = new();

        ClientMock
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((request, _) =>
            {
                byte[] buffer = new byte[16];
                request.InputStream.ReadExactly(buffer);
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        // When / Then: saving should propagate IOException from ThrowingStream.
        Assert.That(
            async () => await Repository.SaveAttachment(templateId, attachmentStream, attachmentName, CancellationToken.None),
            Throws.TypeOf<IOException>());

        ClientMock.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Once);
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

    private sealed class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 0;
        public override long Position
        {
            get => 0;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new IOException("Read failed");
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
