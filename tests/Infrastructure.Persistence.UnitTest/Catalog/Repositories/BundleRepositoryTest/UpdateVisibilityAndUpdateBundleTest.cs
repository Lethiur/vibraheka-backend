using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateVisibilityAndUpdateBundleTest : GenericBundleRepositoryTest
{
    private Mock<ITable> TableMock = default!;

    [SetUp]
    public void SetUpTable()
    {
        TableMock = new Mock<ITable>();
        TableMock.Setup(t => t.TableName).Returns("Catalog-Bundles");
        ContextMock.Setup(c => c.GetTargetTable<BundleDBModel>()).Returns(TableMock.Object);
    }

    [Test]
    [DisplayName("Should set IsActive to 1 with attribute_exists condition when ActivateBundleAsync succeeds")]
    public async Task ShouldActivateBundleWhenUpdateItemSucceeds()
    {
        string bundleId = Guid.NewGuid().ToString();
        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), CancellationToken.None))
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await Repository.ActivateBundleAsync(bundleId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        DynamoDbClientMock.Verify(x => x.UpdateItemAsync(
            It.Is<UpdateItemRequest>(r =>
                r.TableName == "Catalog-Bundles" &&
                r.Key[nameof(BundleDBModel.BundleID)].S == bundleId &&
                r.UpdateExpression == "set #status = :status" &&
                r.ExpressionAttributeNames["#status"] == nameof(BundleDBModel.IsActive) &&
                r.ExpressionAttributeValues[":status"].N == "1" &&
                r.ConditionExpression == "attribute_exists(#pk)"),
            CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should set IsActive to 0 and map ConditionalCheckFailedException to CAT-018")]
    public async Task ShouldDeactivateBundleAndMapNotFound()
    {
        string bundleId = Guid.NewGuid().ToString();
        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), CancellationToken.None))
            .ThrowsAsync(new ConditionalCheckFailedException("missing"));

        Result<Unit> result = await Repository.DeactivateBundleAsync(bundleId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound));
    }

    [Test]
    [DisplayName("Should map unexpected DynamoDB error on visibility update to CAT-015")]
    public async Task ShouldMapUnexpectedVisibilityErrorToCat015()
    {
        string bundleId = Guid.NewGuid().ToString();
        DynamoDbClientMock
            .Setup(x => x.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("boom"));

        Result<Unit> result = await Repository.DeactivateBundleAsync(bundleId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProductVisibility));
    }

    [Test]
    [DisplayName("Should save updated bundle and map failure to CAT-016")]
    public async Task ShouldUpdateBundleAndMapErrors()
    {
        BundleEntity bundle = new() { BundleID = "bundle-update-1", Name = "Updated" };
        ContextMock
            .Setup(x => x.SaveAsync(
                It.Is<BundleDBModel>(m => m.BundleID == bundle.BundleID && m.Name == "Updated"),
                CancellationToken.None))
            .Returns(Task.CompletedTask);

        Result<Unit> successResult = await Repository.UpdateBundleAsync(bundle, CancellationToken.None);
        Assert.That(successResult.IsSuccess, Is.True);

        ContextMock
            .Setup(x => x.SaveAsync(It.IsAny<BundleDBModel>(), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("save failed"));

        Result<Unit> errorResult = await Repository.UpdateBundleAsync(bundle, CancellationToken.None);
        Assert.That(errorResult.IsFailure, Is.True);
        Assert.That(errorResult.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct));
    }
}
