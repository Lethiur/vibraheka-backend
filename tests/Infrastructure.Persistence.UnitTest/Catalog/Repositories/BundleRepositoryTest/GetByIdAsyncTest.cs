using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetByIdAsyncTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should map a DynamoDB bundle to a domain bundle")]
    public async Task ShouldMapBundleWhenDynamoDbReturnsModel()
    {
        // Given: DynamoDB contains a bundle with a component snapshot.
        string bundleId = "bundle-repository-001";
        BundleDBModel model = new()
        {
            BundleID = bundleId,
            Name = "Repository bundle",
            IsActive = true,
            Items =
            [
                new BundleItemDBModel
                {
                    BundleID = bundleId,
                    ReferenceID = "event-001",
                    Quantity = 3
                }
            ]
        };
        ContextMock
            .Setup(context => context.LoadAsync<BundleDBModel>(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(model);

        // When: the repository loads the bundle.
        Result<BundleEntity> result = await Repository.GetByIdAsync(bundleId, CancellationToken.None);

        // Then: aggregate and nested component data are mapped.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.BundleID, Is.EqualTo(bundleId), "Expected bundle identifier");
        Assert.That(result.Value.Items.Single().ReferenceID, Is.EqualTo("event-001"),
            "Expected component reference identifier");
        Assert.That(result.Value.Items.Single().Quantity, Is.EqualTo(3), "Expected component quantity");
        ContextMock.Verify(
            context => context.LoadAsync<BundleDBModel>(
                It.Is<string>(id => id == bundleId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one DynamoDB load");
        ContextMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return BundleNotFound when DynamoDB has no bundle")]
    public async Task ShouldReturnBundleNotFoundWhenBundleDoesNotExist()
    {
        // Given: DynamoDB reports no model for the requested identifier.
        string bundleId = "bundle-repository-missing";
        ContextMock
            .Setup(context => context.LoadAsync<BundleDBModel>(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BundleDBModel)null!);

        // When: the repository loads the missing bundle.
        Result<BundleEntity> result = await Repository.GetByIdAsync(bundleId, CancellationToken.None);

        // Then: the catalog not-found error is returned.
        Assert.That(result.IsFailure, Is.True, "Expected missing bundle to fail");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound),
            $"Expected '{CatalogErrors.BundleNotFound}' but got '{result.Error}'");
        ContextMock.Verify(
            context => context.LoadAsync<BundleDBModel>(
                "bundle-repository-missing",
                CancellationToken.None),
            Times.Once,
            "Expected one DynamoDB load for the missing bundle");
        ContextMock.VerifyNoOtherCalls();
    }
}
