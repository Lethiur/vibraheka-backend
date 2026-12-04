using System.Text;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;

namespace VibraHeka.Infrastructure.IntegrationTests.Persistence.S3.EmailTemplateStorageRepositoryTest;

[TestFixture]
[Category("Integration")]
public class SaveAttachmentTest : GenericEmailTemplateStorageRepositoryIntegrationTest
{
    [Test]
    public async Task ShouldUploadAttachmentToS3FromStartWhenSaveAttachmentIsCalled()
    {
        // Given: a valid attachment stream with non-zero initial position to verify direct upload from position 0.
        string templateId = Guid.NewGuid().ToString("N");
        string attachmentName = $"{Guid.NewGuid():N}.bin";
        byte[] expectedBytes = Encoding.UTF8.GetBytes("attachment-data");

        await using MemoryStream attachmentStream = new(expectedBytes);
        attachmentStream.Position = 2;

        // When: saving the attachment.
        Result<string> result = await Repository.SaveAttachment(templateId, attachmentStream, attachmentName, TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(attachmentStream.CanRead, Is.True);

        string objectKey = $"{templateId}/attachments/{attachmentName}";
        using (GetObjectResponse response =
               await S3.GetObjectAsync(BucketName, objectKey, TestCancellationToken))
        await using (Stream responseStream = response.ResponseStream)
        {
            using MemoryStream ms = new();
            await responseStream.CopyToAsync(ms, TestCancellationToken);
            byte[] actualBytes = ms.ToArray();

            Assert.That(actualBytes, Is.EqualTo(expectedBytes));
        }

        // Remote cleanup.
        await S3.DeleteObjectAsync(BucketName, objectKey, TestCancellationToken);
    }
}
