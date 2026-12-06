using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SaveAsyncTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should save a bundle and return the domain aggregate")]
    public async Task ShouldSaveBundleAndReturnDomainAggregate()
    {
        // Given: DynamoDB accepts the mapped bundle.
        BundleEntity bundle = new() { BundleID = "bundle-repository-save", Name = "Saved bundle" };
        ContextMock.Setup(context => context.SaveAsync(
                It.Is<BundleDBModel>(model => model.BundleID == bundle.BundleID),
                CancellationToken.None))
            .Returns(Task.CompletedTask);

        // When: the repository saves the bundle.
        Result<BundleEntity> result = await Repository.SaveAsync(bundle, CancellationToken.None);

        // Then: the same aggregate is returned successfully.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected save success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.BundleID, Is.EqualTo(bundle.BundleID));
        ContextMock.Verify(
            context => context.SaveAsync(
                It.Is<BundleDBModel>(model => model.BundleID == bundle.BundleID),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
