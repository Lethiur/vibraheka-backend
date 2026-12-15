using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Moq;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Domain.Entities;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;
using UserPaginationErrors = VibraHeka.Domain.Users.Errors.UserErrors;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.Repository.UserRepositoryTest;

/// <summary>
/// Verifies bounded DynamoDB scan requests, cursor handling, and AWS error translation for user pages.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class GetPageAsyncTest : GenericUserRepositoryTest
{
    [Test]
    [DisplayName("Should use the requested DynamoDB limit and cursor and return the next key")]
    public async Task ShouldScanRequestedBoundedPage()
    {
        // Given: DynamoDB will return one user and a distinct continuation key.
        const int expectedLimit = 12;
        const string inputCursor = "{\"Id\":\"start-user\"}";
        const string expectedUserId = "page-user";
        const string expectedNextCursor = "{\"Id\":\"next-user\"}";
        Dictionary<string, AttributeValue> expectedStartKey = new()
        {
            ["Id"] = new AttributeValue { S = "start-user" }
        };
        Dictionary<string, AttributeValue> lastEvaluatedKey = new()
        {
            ["Id"] = new AttributeValue { S = "next-user" }
        };
        UserDBModel expectedModel = BuildUserModel(expectedUserId);
        SetupScanTable();
        ContextMock
            .Setup(context => context.FromDocument<UserDBModel>(
                It.Is<Document>(document => document != null)))
            .Returns(expectedModel);
        ClientMock
            .Setup(client => client.ScanAsync(
                It.Is<ScanRequest>(request =>
                    request.TableName == "Users-Profiles"
                    && request.Limit == expectedLimit
                    && request.ExclusiveStartKey != null
                    && request.ExclusiveStartKey.Count == expectedStartKey.Count
                    && request.ExclusiveStartKey["Id"].S == expectedStartKey["Id"].S),
                It.Is<CancellationToken>(token => token == CancellationToken.None)))
            .ReturnsAsync(new ScanResponse
            {
                Items = [new Dictionary<string, AttributeValue> { ["Id"] = new AttributeValue { S = expectedUserId } }],
                LastEvaluatedKey = lastEvaluatedKey
            });

        // When: the repository requests the next page using its internal cursor.
        Result<UserPage> result = await Repository.GetPageAsync(
            expectedLimit,
            inputCursor,
            CancellationToken.None);

        // Then: the exact limit and start key reach DynamoDB, and its next key is retained.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected the bounded scan to succeed but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.Items.Select(user => user.Id), Is.EqualTo(new[] { expectedUserId }),
            $"Expected the returned user ID '{expectedUserId}' but got '{string.Join(", ", result.Value.Items.Select(user => user.Id))}'");
        Assert.That(result.Value.ContinuationKey, Is.EqualTo(expectedNextCursor),
            $"Expected next cursor '{expectedNextCursor}' but got '{result.Value.ContinuationKey}'");
        ClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request =>
                    request.TableName == "Users-Profiles"
                    && request.Limit == expectedLimit
                    && request.ExclusiveStartKey != null
                    && request.ExclusiveStartKey.Count == 1
                    && request.ExclusiveStartKey["Id"].S == "start-user"),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one scan with the supplied page size and exact exclusive start key.");
        ContextMock.Verify(
            context => context.GetTargetTable<UserDBModel>(),
            Times.Once,
            "Expected the repository to resolve the users table once.");
        ContextMock.Verify(
            context => context.FromDocument<UserDBModel>(
                It.Is<Document>(document => document != null)),
            Times.Once,
            "Expected the returned DynamoDB item to be mapped once.");
        VerifyInformationLog();
        TableMock.VerifyGet(
            table => table.TableName,
            Times.Once,
            "Expected the scan to read the users table name once.");
        ContextMock.VerifyNoOtherCalls();
        ClientMock.VerifyNoOtherCalls();
        LoggerMock.VerifyNoOtherCalls();
        TableMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should preserve DynamoDB continuation key when a scan page has no items")]
    public async Task ShouldPreserveContinuationKeyForEmptyPage()
    {
        // Given: DynamoDB returns no items but provides a key for the following scan page.
        const int expectedLimit = 7;
        const string expectedCursor = "{\"Id\":\"after-empty-page\"}";
        Dictionary<string, AttributeValue> lastEvaluatedKey = new()
        {
            ["Id"] = new AttributeValue { S = "after-empty-page" }
        };
        SetupScanTable();
        ClientMock
            .Setup(client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.Limit == expectedLimit
                    && request.ExclusiveStartKey == null),
                It.Is<CancellationToken>(token => token == CancellationToken.None)))
            .ReturnsAsync(new ScanResponse
            {
                Items = [],
                LastEvaluatedKey = lastEvaluatedKey
            });

        // When: the repository reads a page with no preceding cursor.
        Result<UserPage> result = await Repository.GetPageAsync(
            expectedLimit,
            null,
            CancellationToken.None);

        // Then: the empty result still exposes the opaque internal next key for the controller to protect.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected the empty scan page to succeed but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.Items, Is.Empty,
            $"Expected no users in the page but got {result.Value.Items.Count}");
        Assert.That(result.Value.ContinuationKey, Is.EqualTo(expectedCursor),
            $"Expected next cursor '{expectedCursor}' but got '{result.Value.ContinuationKey}'");
        ClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.TableName == "Users-Profiles"
                    && request.Limit == expectedLimit
                    && request.ExclusiveStartKey == null),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one bounded first-page scan with no exclusive start key.");
        ContextMock.Verify(
            context => context.GetTargetTable<UserDBModel>(),
            Times.Once,
            "Expected the repository to resolve the users table once.");
        VerifyInformationLog();
        TableMock.VerifyGet(
            table => table.TableName,
            Times.Once,
            "Expected the scan to read the users table name once.");
        ContextMock.VerifyNoOtherCalls();
        ClientMock.VerifyNoOtherCalls();
        LoggerMock.VerifyNoOtherCalls();
        TableMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject a malformed internal cursor without scanning DynamoDB")]
    public async Task ShouldRejectMalformedCursorBeforeScanning()
    {
        // Given: the repository receives a cursor that is not valid JSON.
        const string invalidCursor = "not-json";

        // When: the repository attempts to read the page from that cursor.
        Result<UserPage> result = await Repository.GetPageAsync(
            10,
            invalidCursor,
            CancellationToken.None);

        // Then: the cursor error is explicit and DynamoDB is never called.
        Assert.That(result.IsFailure, Is.True,
            $"Expected an invalid cursor failure but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(UserPaginationErrors.InvalidContinuationToken),
            $"Expected invalid-cursor error '{UserPaginationErrors.InvalidContinuationToken}' but got '{result.Error}'");
        ClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request => request != null),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never,
            "Expected an invalid internal cursor to be rejected before ScanAsync is called.");
        ClientMock.VerifyNoOtherCalls();
        ContextMock.VerifyNoOtherCalls();
        LoggerMock.VerifyNoOtherCalls();
        TableMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should map AWS validation exceptions to persistence failure and log the exception")]
    public async Task ShouldMapAwsValidationExceptionToUnexpectedError()
    {
        // Given: DynamoDB throws a service exception whose code resembles cursor validation.
        AmazonDynamoDBException serviceException = new("The scan request was rejected by the service.")
        {
            ErrorCode = "ValidationException"
        };
        SetupScanTable();
        ClientMock
            .Setup(client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.TableName == "Users-Profiles"
                    && request.Limit == 10
                    && request.ExclusiveStartKey == null),
                It.Is<CancellationToken>(token => token == CancellationToken.None)))
            .ThrowsAsync(serviceException);

        // When: the repository performs the scan and the AWS SDK reports the failure.
        Result<UserPage> result = await Repository.GetPageAsync(
            10,
            null,
            CancellationToken.None);

        // Then: the AWS exception is treated as an ordinary persistence failure, not a cursor error.
        Assert.That(result.IsFailure, Is.True,
            $"Expected a failed scan but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(UserErrors.UnexpectedError),
            $"Expected persistence error '{UserErrors.UnexpectedError}' but got '{result.Error}'");
        Assert.That(result.Error, Is.Not.EqualTo(UserPaginationErrors.InvalidContinuationToken),
            $"Expected an AWS service failure not to become '{UserPaginationErrors.InvalidContinuationToken}'");
        ClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.TableName == "Users-Profiles"
                    && request.Limit == 10
                    && request.ExclusiveStartKey == null),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one DynamoDB scan before the AWS exception was handled.");
        ContextMock.Verify(
            context => context.GetTargetTable<UserDBModel>(),
            Times.Once,
            "Expected the repository to resolve the users table once before scanning.");
        VerifyErrorLog(serviceException);
        TableMock.VerifyGet(
            table => table.TableName,
            Times.Once,
            "Expected the scan to read the users table name once before the service failure.");
        ContextMock.VerifyNoOtherCalls();
        ClientMock.VerifyNoOtherCalls();
        LoggerMock.VerifyNoOtherCalls();
        TableMock.VerifyNoOtherCalls();
    }
}
