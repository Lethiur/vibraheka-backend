using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetByIdAsyncTest : GenericBundleAdapterTest
{
    [Test]
    [DisplayName("Should expose the repository bundle lookup through the port adapter")]
    public async Task ShouldExposeBundleLookupThroughAdapter()
    {
        // Given: DynamoDB returns a valid bundle model to the concrete repository.
        string bundleId = "bundle-adapter-001";
        ContextMock
            .Setup(context => context.LoadAsync<BundleDBModel>(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BundleDBModel
            {
                BundleID = bundleId,
                Name = "Adapter bundle",
                IsActive = true
            });

        // When: the port adapter is asked for the bundle.
        Result<BundleEntity> result = await Adapter.GetByIdAsync(bundleId, CancellationToken.None);

        // Then: the adapter exposes the domain result without changing it.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected adapter success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.BundleID, Is.EqualTo(bundleId),
            $"Expected bundle id '{bundleId}' but got '{result.Value.BundleID}'");
        ContextMock.Verify(
            context => context.LoadAsync<BundleDBModel>(
                It.Is<string>(id => id == bundleId),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one repository lookup through the adapter");
        ContextMock.VerifyNoOtherCalls();
    }
}
