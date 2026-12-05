using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using MediatR;
using Moq;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SubscriptionPlanRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SubscriptionPlanRepositoryTest : GenericSubscriptionPlanRepositoryTest
{
    private Mock<ITable> _tableMock = default!;

    [SetUp]
    public void SetUpTable()
    {
        _tableMock = new Mock<ITable>();
        _tableMock.Setup(t => t.TableName).Returns("Catalog-SubscriptionPlans");
        ContextMock
            .Setup(c => c.GetTargetTable<SubscriptionPlanDBModel>())
            .Returns(_tableMock.Object);
    }

    [Test]
    [DisplayName("Should persist mapped SubscriptionPlanDBModel and return entity when SaveSubscriptionPlanAsync succeeds")]
    public async Task ShouldSaveAndReturnEntityWhenSaveSucceeds()
    {
        SubscriptionPlanEntity entity = new()
        {
            SubscriptionPlanID = Guid.NewGuid().ToString(),
            Name = "Plan Mensual",
            Description = "Acceso completo mensual",
            IsActive = true,
            IncludesFullCatalog = true,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = "admin",
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "admin"
        };

        ContextMock
            .Setup(x => x.SaveAsync(It.IsAny<SubscriptionPlanDBModel>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        Result<SubscriptionPlanEntity> result =
            await Repository.SaveSubscriptionPlanAsync(entity, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.SubscriptionPlanID, Is.EqualTo(entity.SubscriptionPlanID));
        Assert.That(result.Value.IncludesFullCatalog, Is.True);

        ContextMock.Verify(
            x => x.SaveAsync(
                It.Is<SubscriptionPlanDBModel>(m =>
                    m.SubscriptionPlanID == entity.SubscriptionPlanID &&
                    m.Name == entity.Name &&
                    m.Description == entity.Description &&
                    m.IsActive == entity.IsActive &&
                    m.IncludesFullCatalog == entity.IncludesFullCatalog),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);
    }

    [Test]
    [DisplayName("Should return mapped entities when GetAllAsync succeeds")]
    public async Task ShouldReturnMappedEntitiesWhenGetAllSucceeds()
    {
        List<SubscriptionPlanDBModel> dbModels =
        [
            new()
            {
                SubscriptionPlanID = "plan-1",
                Name = "Plan 1",
                Description = "Desc 1",
                IsActive = true,
                IncludesFullCatalog = true
            }
        ];

        Mock<IAsyncSearch<SubscriptionPlanDBModel>> searchMock = new();
        searchMock
            .Setup(x => x.GetRemainingAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbModels);

        ContextMock
            .Setup(x => x.ScanAsync<SubscriptionPlanDBModel>(It.IsAny<IEnumerable<ScanCondition>>()))
            .Returns(searchMock.Object);

        Result<IEnumerable<SubscriptionPlanEntity>> result =
            await Repository.GetAllAsync(CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        List<SubscriptionPlanEntity> list = result.Value.ToList();
        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].SubscriptionPlanID, Is.EqualTo("plan-1"));
        Assert.That(list[0].IncludesFullCatalog, Is.True);

        searchMock.Verify(x => x.GetRemainingAsync(CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should update IsActive to 1 with attribute_exists condition when ActivateSubscriptionPlanAsync succeeds")]
    public async Task ShouldUpdateIsActiveTo1WithConditionWhenActivateSucceeds()
    {
        string planId = Guid.NewGuid().ToString();

        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await Repository.ActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);

        DynamoDbClientMock.Verify(
            x => x.UpdateItemAsync(
                It.Is<UpdateItemRequest>(r =>
                    r.TableName == "Catalog-SubscriptionPlans" &&
                    r.Key[nameof(SubscriptionPlanDBModel.SubscriptionPlanID)].S == planId &&
                    r.UpdateExpression == "set #status = :status" &&
                    r.ConditionExpression == "attribute_exists(#pk)" &&
                    r.ExpressionAttributeNames["#status"] == "IsActive" &&
                    r.ExpressionAttributeNames["#pk"] == nameof(SubscriptionPlanDBModel.SubscriptionPlanID) &&
                    r.ExpressionAttributeValues[":status"].N == "1"),
                CancellationToken.None),
            Times.Once);
    }

    [Test]
    [DisplayName("Should update IsActive to 0 with attribute_exists condition when DeActivateSubscriptionPlanAsync succeeds")]
    public async Task ShouldUpdateIsActiveTo0WithConditionWhenDeactivateSucceeds()
    {
        string planId = Guid.NewGuid().ToString();

        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await Repository.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);

        DynamoDbClientMock.Verify(
            x => x.UpdateItemAsync(
                It.Is<UpdateItemRequest>(r =>
                    r.TableName == "Catalog-SubscriptionPlans" &&
                    r.Key[nameof(SubscriptionPlanDBModel.SubscriptionPlanID)].S == planId &&
                    r.ConditionExpression == "attribute_exists(#pk)" &&
                    r.ExpressionAttributeValues[":status"].N == "0"),
                CancellationToken.None),
            Times.Once);
    }

    [Test]
    [DisplayName("Should return CAT-007 when ActivateSubscriptionPlanAsync throws ConditionalCheckFailedException")]
    public async Task ShouldReturnNotFoundWhenActivateThrowsConditionalCheckFailed()
    {
        string planId = Guid.NewGuid().ToString();

        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConditionalCheckFailedException("The conditional request failed"));

        Result<Unit> result = await Repository.ActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }

    [Test]
    [DisplayName("Should return CAT-007 when DeActivateSubscriptionPlanAsync throws ConditionalCheckFailedException")]
    public async Task ShouldReturnNotFoundWhenDeactivateThrowsConditionalCheckFailed()
    {
        string planId = Guid.NewGuid().ToString();

        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConditionalCheckFailedException("The conditional request failed"));

        Result<Unit> result = await Repository.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }

    [Test]
    [DisplayName("Should return CAT-015 when unexpected exception occurs during DeActivateSubscriptionPlanAsync")]
    public async Task ShouldReturnFailedToUpdateProductVisibilityWhenUnexpectedExceptionOccurs()
    {
        string planId = Guid.NewGuid().ToString();

        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        Result<Unit> result = await Repository.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(
            result.Error,
            Is.EqualTo(CatalogErrors.FailedToUpdateProductVisibility),
            $"Expected '{CatalogErrors.FailedToUpdateProductVisibility}' (CAT-015) but got '{result.Error}'");
    }
}
