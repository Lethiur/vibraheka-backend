using System.ComponentModel;
using CSharpFunctionalExtensions;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Infrastructure.Entities;
using VibraHeka.Infrastructure.Mappers;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace VibraHeka.Infrastructure.IntegrationTests.Persistence.Repository.SubscriptionRepositoryTest;

[TestFixture]
public class GetSubscriptionDetailsForUserTest : GenericSubscriptionRepositoryIntegrationTest
{
    private SubscriptionEntity? PersistedSubscription;

    [TearDown]
    public async Task CleanupPersistedSubscription()
    {
        // Remove the integration record so reruns do not accumulate test data in DynamoDB.
        if (PersistedSubscription is not null)
        {
            await _repository.DeleteSubscriptionForUser(PersistedSubscription, CancellationToken.None);
            PersistedSubscription = null;
        }
    }

    [Test]
    [DisplayName("Should preserve EndDate, SubscriptionStatus, and OrderStatus through DynamoDB round-trip")]
    public async Task ShouldReturnSubscriptionForUserWhenItExists()
    {
        // Given: a subscription with non-default values for each field persisted by this repository.
        string userId = Guid.NewGuid().ToString();
        DateTimeOffset expectedEndDate = new(2030, 7, 12, 0, 0, 0, TimeSpan.Zero);
        SubscriptionEntity entity = new()
        {
            SubscriptionID = Guid.NewGuid().ToString(),
            UserID = userId,
            ExternalSubscriptionItemID = _stripeConfig.SubscriptionID,
            ExternalCustomerID = "cus_test_" + Guid.NewGuid().ToString("N"),
            EndDate = expectedEndDate,
            SubscriptionStatus = SubscriptionStatus.ToBeCancelled,
            Status = OrderStatus.PartiallyRefunded,
            Created = DateTime.UtcNow,
            CreatedBy = "integration-test"
        };
        PersistedSubscription = entity;

        Result<SubscriptionEntity> saveResult =
            await _repository.SaveSubscriptionAsync(entity, CancellationToken.None);
        Assert.That(saveResult.IsSuccess, Is.True,
            $"Expected the subscription to save successfully but got '{(saveResult.IsFailure ? saveResult.Error : "N/A")}'");

        // When: the repository reads the subscription back by its user ID.
        Result<SubscriptionEntity> result = await _repository.GetSubscriptionDetailsForUser(userId, CancellationToken.None);

        // Then: the round-trip preserves the end date and both status fields.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected the subscription to be found but got '{(result.IsFailure ? result.Error : "N/A")}'");
        Assert.That(result.Value.UserID, Is.EqualTo(userId),
            $"Expected user ID {userId} but got {result.Value.UserID}");
        Assert.That(result.Value.SubscriptionID, Is.EqualTo(entity.SubscriptionID),
            $"Expected subscription ID {entity.SubscriptionID} but got {result.Value.SubscriptionID}");
        Assert.That(result.Value.EndDate, Is.EqualTo(expectedEndDate),
            $"Expected end date {expectedEndDate} but got {result.Value.EndDate}");
        Assert.That(result.Value.SubscriptionStatus, Is.EqualTo(SubscriptionStatus.ToBeCancelled),
            $"Expected subscription status {SubscriptionStatus.ToBeCancelled} but got {result.Value.SubscriptionStatus}");
        Assert.That(result.Value.Status, Is.EqualTo(OrderStatus.PartiallyRefunded),
            $"Expected order status {OrderStatus.PartiallyRefunded} but got {result.Value.Status}");
    }

    [Test]
    public async Task ShouldReturnNoSubscriptionFoundWhenUserHasNoSubscription()
    {
        // Given: un user id sin suscripciones registradas.
        string userIdWithoutSubscription = Guid.NewGuid().ToString();

        // When: se consulta la suscripcion para ese usuario.
        Result<SubscriptionEntity> result =
            await _repository.GetSubscriptionDetailsForUser(userIdWithoutSubscription, CancellationToken.None);

        // Then: debe mapear al error funcional de no suscripcion encontrada.
        Assert.That(result.IsFailure, Is.True,
            $"Expected lookup failure for user {userIdWithoutSubscription} but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(SubscriptionErrors.NoSubscriptionFound),
            $"Expected error {SubscriptionErrors.NoSubscriptionFound} but got {result.Error}");
    }

    [Test]
    public async Task ShouldMapFindOneByIndexCatchErrorToSubscriptionErrorWhenIndexIsInvalid()
    {
        // Given: un repositorio con indice invalido para forzar excepcion en Query/GetRemaining de FindOneByIndex.
        AWSConfig invalidConfig = new()
        {
            EmailTemplatesBucketName = _configuration.EmailTemplatesBucketName,
            ClientId = _configuration.ClientId,
            UserPoolId = _configuration.UserPoolId,
            Location = _configuration.Location,
            Profile = _configuration.Profile,
            PasswordResetTokenSecret = _configuration.PasswordResetTokenSecret,
            Environment = "VibraHeka-test",
            SubscriptionUserIdIndex = $"invalid-index-{Guid.NewGuid():N}",
            SettingsNameSpace = _configuration.SettingsNameSpace
        };

        SubscriptionRepository invalidRepository = new(
            invalidConfig,
            _client,
            _dynamoDbContext,
            new SubscriptionEntityMapper(),
            CreateTestLogger<SubscriptionRepository>());

        // When: se consulta usando repositorio configurado con indice invalido.
        Result<SubscriptionEntity> result =
            await invalidRepository.GetSubscriptionDetailsForUser(Guid.NewGuid().ToString(), CancellationToken.None);

        // Then: el catch de FindOneByIndex debe terminar mapeado al error de suscripción.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure for invalid index {invalidConfig.SubscriptionUserIdIndex} but got success: {result.IsSuccess}");
        Assert.That(result.Error, Is.EqualTo(SubscriptionErrors.ErrorWhileSubscribing),
            $"Expected error {SubscriptionErrors.ErrorWhileSubscribing} but got {result.Error}");
        Assert.That(result.Error, Is.Not.EqualTo(SubscriptionErrors.NoSubscriptionFound),
            $"Expected a persistence error rather than {SubscriptionErrors.NoSubscriptionFound}, but got {result.Error}");
    }
}
