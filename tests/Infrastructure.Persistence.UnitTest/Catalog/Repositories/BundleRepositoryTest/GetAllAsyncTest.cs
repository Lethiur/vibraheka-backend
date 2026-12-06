using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetAllAsyncTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should return all mapped bundles")]
    public async Task ShouldReturnAllMappedBundles()
    {
        // Given: DynamoDB returns a bundle collection.
        Mock<IAsyncSearch<BundleDBModel>> searchMock = new();
        searchMock.Setup(search => search.GetRemainingAsync(CancellationToken.None))
            .ReturnsAsync([new BundleDBModel { BundleID = "bundle-repository-all" }]);
        ContextMock.Setup(context => context.ScanAsync<BundleDBModel>(
                It.Is<IEnumerable<ScanCondition>>(conditions => !conditions.Any())))
            .Returns(searchMock.Object);

        // When: all bundles are requested.
        Result<IEnumerable<BundleEntity>> result = await Repository.GetAllAsync(CancellationToken.None);

        // Then: all models are mapped.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected get-all success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Single().BundleID, Is.EqualTo("bundle-repository-all"));
        ContextMock.Verify(
            context => context.ScanAsync<BundleDBModel>(
                It.Is<IEnumerable<ScanCondition>>(conditions => !conditions.Any())),
            Times.Once);
        searchMock.Verify(
            search => search.GetRemainingAsync(CancellationToken.None),
            Times.Once);
        searchMock.VerifyNoOtherCalls();
        ContextMock.VerifyNoOtherCalls();
    }
}
