using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class DeleteAsyncTest : GenericBundleAdapterTest
{
    [Test]
    [DisplayName("Should delete a bundle through the adapter")]
    public async Task ShouldDeleteBundleThroughAdapter()
    {
        // Given: DynamoDB accepts the bundle deletion.
        ContextMock
            .Setup(context => context.DeleteAsync(
                It.Is<BundleDBModel>(model => model.BundleID == "bundle-adapter-delete"),
                CancellationToken.None))
            .Returns(Task.CompletedTask);

        // When: the adapter deletes the bundle.
        Result<MediatR.Unit> result = await Adapter.DeleteAsync("bundle-adapter-delete", CancellationToken.None);

        // Then: deletion succeeds.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected delete success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        ContextMock.Verify(
            context => context.DeleteAsync(
                It.Is<BundleDBModel>(model => model.BundleID == "bundle-adapter-delete"),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
