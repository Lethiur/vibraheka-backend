using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class DeleteAsyncTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should delete a bundle")]
    public async Task ShouldDeleteBundle()
    {
        // Given: DynamoDB accepts deletion of the requested key.
        ContextMock.Setup(context => context.DeleteAsync(
                It.Is<BundleDBModel>(model => model.BundleID == "bundle-repository-delete"),
                CancellationToken.None))
            .Returns(Task.CompletedTask);

        // When: the repository deletes the bundle.
        Result<MediatR.Unit> result = await Repository.DeleteAsync(
            "bundle-repository-delete", CancellationToken.None);

        // Then: deletion succeeds.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected delete success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        ContextMock.Verify(
            context => context.DeleteAsync(
                It.Is<BundleDBModel>(model => model.BundleID == "bundle-repository-delete"),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
