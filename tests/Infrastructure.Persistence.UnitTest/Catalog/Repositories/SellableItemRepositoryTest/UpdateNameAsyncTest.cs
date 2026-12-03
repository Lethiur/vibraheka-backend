using System.ComponentModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using MediatR;
using Moq;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SellableItemRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateNameAsyncTest : GenericSellableItemRepositoryTest
{
    private Mock<ITable> _tableMock = default!;

    [SetUp]
    public void SetUpTable()
    {
        _tableMock = new Mock<ITable>();
        _tableMock.Setup(t => t.TableName).Returns("Catalog-SellableItems");
        ContextMock.Setup(c => c.GetTargetTable<SellableItemDBModel>()).Returns(_tableMock.Object);
    }

    [Test]
    [DisplayName("Should send partial UpdateItemRequest updating only Name, LastModified, and LastModifiedBy")]
    public async Task ShouldUpdateNameWithPartialUpdate()
    {
        UpdateItemRequest? capturedRequest = null;
        DynamoDbClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateItemRequest, CancellationToken>((req, _) => capturedRequest = req)
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await Repository.UpdateNameAsync("si-1", "New Name", "admin-1", CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.ConditionExpression, Is.EqualTo("attribute_exists(#pk)"));
        Assert.That(capturedRequest.ExpressionAttributeValues[":name"].S, Is.EqualTo("New Name"));
        Assert.That(capturedRequest.ExpressionAttributeValues[":lastModifiedBy"].S, Is.EqualTo("admin-1"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("ExternalProductID"));
    }

    [Test]
    [DisplayName("Should return CAT-001 when ConditionalCheckFailedException is thrown")]
    public async Task ShouldReturnNotFoundOnConditionalCheckFailed()
    {
        DynamoDbClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConditionalCheckFailedException("Does not exist"));

        Result<Unit> result = await Repository.UpdateNameAsync("missing-si", "New Name", "admin-1", CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
    }
}
