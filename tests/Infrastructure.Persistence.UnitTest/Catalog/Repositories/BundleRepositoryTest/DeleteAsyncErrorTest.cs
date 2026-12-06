using System.ComponentModel;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class DeleteAsyncErrorTest : GenericBundleRepositoryTest
{
    [Test]
    [DisplayName("Should propagate a generic delete persistence error")]
    public async Task ShouldPropagateGenericDeletePersistenceError()
    {
        // Given: DynamoDB rejects the delete operation.
        ContextMock.Setup(context => context.DeleteAsync(
                It.IsAny<BundleDBModel>(), CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("delete failed"));

        // When: the repository deletes a bundle.
        CSharpFunctionalExtensions.Result<MediatR.Unit> result =
            await Repository.DeleteAsync("bundle-delete-error", CancellationToken.None);

        // Then: non-not-found persistence errors are propagated unchanged.
        Assert.That(result.IsFailure, Is.True, "Expected delete failure");
        Assert.That(result.Error, Is.EqualTo(GenericPersistenceErrors.GeneralError),
            $"Expected '{GenericPersistenceErrors.GeneralError}' but got '{result.Error}'");
        ContextMock.Verify(
            context => context.DeleteAsync(
                It.Is<BundleDBModel>(
                    model => model.BundleID == "bundle-delete-error"),
                CancellationToken.None),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
    }
}
