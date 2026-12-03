using System.ComponentModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using MediatR;
using Moq;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SubscriptionPlanRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateSubscriptionPlanAsyncTest : GenericSubscriptionPlanRepositoryTest
{
    private Mock<ITable> _tableMock = default!;

    [SetUp]
    public void SetUpTable()
    {
        _tableMock = new Mock<ITable>();
        _tableMock.Setup(t => t.TableName).Returns("Catalog-SubscriptionPlans");
        ContextMock.Setup(c => c.GetTargetTable<SubscriptionPlanDBModel>()).Returns(_tableMock.Object);
    }

    [Test]
    [DisplayName("Should send partial UpdateItemRequest with attribute_exists condition and return Success")]
    public async Task ShouldSendPartialUpdateAndReturnSuccess()
    {
        SubscriptionPlanEntity entity = new()
        {
            SubscriptionPlanID = "plan-123",
            Name = "Updated Plan",
            Description = "Updated Description",
            IncludesFullCatalog = true,
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "admin-1"
        };

        UpdateItemRequest? capturedRequest = null;
        DynamoDbClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateItemRequest, CancellationToken>((req, _) => capturedRequest = req)
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await Repository.UpdateSubscriptionPlanAsync(entity, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.ConditionExpression, Is.EqualTo("attribute_exists(#pk)"));
        Assert.That(capturedRequest.ExpressionAttributeValues[":includesFullCatalog"].N, Is.EqualTo("1"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("IsActive"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("Created"));
    }

    [Test]
    [DisplayName("Should return CAT-007 when ConditionalCheckFailedException is thrown")]
    public async Task ShouldReturnNotFoundOnConditionalCheckFailed()
    {
        DynamoDbClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConditionalCheckFailedException("Does not exist"));

        Result<Unit> result = await Repository.UpdateSubscriptionPlanAsync(
            new SubscriptionPlanEntity { SubscriptionPlanID = "missing-plan", Name = "N", Description = "D" },
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }
}
