using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetAllAsyncTest : GenericBundleAdapterTest
{
    [Test]
    [DisplayName("Should return all bundles through the adapter")]
    public async Task ShouldReturnAllBundlesThroughAdapter()
    {
        // Given: the DynamoDB search returns one bundle.
        Mock<IAsyncSearch<BundleDBModel>> searchMock = new();
        searchMock.Setup(search => search.GetRemainingAsync(CancellationToken.None))
            .ReturnsAsync([new BundleDBModel { BundleID = "bundle-adapter-all" }]);
        ContextMock.Setup(context => context.ScanAsync<BundleDBModel>(
                It.IsAny<IEnumerable<ScanCondition>>()))
            .Returns(searchMock.Object);

        // When: all bundles are requested.
        Result<IEnumerable<BundleEntity>> result = await Adapter.GetAllAsync(CancellationToken.None);

        // Then: the mapped collection is returned.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected get-all success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Single().BundleID, Is.EqualTo("bundle-adapter-all"));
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
