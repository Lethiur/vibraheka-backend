using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetAllAsyncErrorTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should map get-all persistence errors to CAT-019")]
    public async Task ShouldMapGetAllPersistenceErrorsToFailedToQueryBundles()
    {
        // Given: the DynamoDB search cannot retrieve its remaining items.
        Mock<IAsyncSearch<BundleDBModel>> searchMock = new();
        searchMock.Setup(search => search.GetRemainingAsync(CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("query failed"));
        ContextMock.Setup(context => context.ScanAsync<BundleDBModel>(
                It.Is<IEnumerable<ScanCondition>>(conditions => !conditions.Any())))
            .Returns(searchMock.Object);

        // When: all bundles are requested.
        Result<IEnumerable<BundleEntity>> result = await Repository.GetAllAsync(CancellationToken.None);

        // Then: persistence errors are mapped to CatalogErrors.FailedToQueryBundles.
        Assert.That(result.IsFailure, Is.True, "Expected get-all failure");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQueryBundles),
            $"Expected '{CatalogErrors.FailedToQueryBundles}' but got '{result.Error}'");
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
