using System.Text;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;

namespace VibraHeka.Infrastructure.IntegrationTests.Services.EmailTemplateStorageServiceTest;

[TestFixture]
[Category("Integration")]
public class AddAttachmentTest : GenericEmailTemplateStorageServiceIntegrationTest
{
    [Test]
    public async Task ShouldReturnAttachmentUrlWhenAddAttachmentIsCalled()
    {
        // Given: a valid attachment stream to verify upload and URL generation.
        string templateId = Guid.NewGuid().ToString("N");
        string attachmentName = $"{Guid.NewGuid():N}.bin";
        byte[] expectedBytes = Encoding.UTF8.GetBytes("attachment-service");
        await using MemoryStream attachmentStream = new(expectedBytes);

        string objectKey = $"{templateId}/attachments/{attachmentName}";

        // When: adding the attachment via the service.
        Result<string> result =
            await Service.AddAttachment(templateId, attachmentStream, attachmentName, TestCancellationToken);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(attachmentStream.CanRead, Is.True);
        Assert.That(
            result.Value,
            Is.EqualTo($"https://{BucketName}.s3.{_configuration.Location}.amazonaws.com/{objectKey}"));

        using (GetObjectResponse response = await S3.GetObjectAsync(BucketName, objectKey, TestCancellationToken))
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
