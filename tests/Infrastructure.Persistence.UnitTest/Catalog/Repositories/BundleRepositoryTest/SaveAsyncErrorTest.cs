using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SaveAsyncErrorTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should propagate a generic save persistence error")]
    public async Task ShouldPropagateGenericSavePersistenceError()
    {
        // Given: DynamoDB rejects the save operation.
        ContextMock.Setup(context => context.SaveAsync(
                It.IsAny<BundleDBModel>(), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("save failed"));

        // When: the repository saves the bundle.
        Result<BundleEntity> result = await Repository.SaveAsync(
            new BundleEntity { BundleID = "bundle-save-error" }, CancellationToken.None);

        // Then: non-not-found persistence errors are not translated by the bundle repository.
        Assert.That(result.IsFailure, Is.True, "Expected save failure");
        Assert.That(result.Error, Is.EqualTo(GenericPersistenceErrors.GeneralError),
            $"Expected '{GenericPersistenceErrors.GeneralError}' but got '{result.Error}'");
        ContextMock.Verify(
            context => context.SaveAsync(
                It.Is<BundleDBModel>(model => model.BundleID == "bundle-save-error"),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
