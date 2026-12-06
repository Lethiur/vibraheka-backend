using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SaveAsyncTest : GenericBundleAdapterTest
{
    [Test]
    [DisplayName("Should save a bundle through the adapter")]
    public async Task ShouldSaveBundleThroughAdapter()
    {
        // Given: DynamoDB accepts the mapped bundle.
        BundleEntity bundle = new() { BundleID = "bundle-adapter-save", Name = "Saved bundle" };
        ContextMock
            .Setup(context => context.SaveAsync(It.IsAny<BundleDBModel>(), CancellationToken.None))
            .Returns(Task.CompletedTask);

        // When: the adapter saves the bundle.
        Result<BundleEntity> result = await Adapter.SaveAsync(bundle, CancellationToken.None);

        // Then: the original aggregate is returned successfully.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected save success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        ContextMock.Verify(
            context => context.SaveAsync(
                It.Is<BundleDBModel>(model => model.BundleID == bundle.BundleID),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
