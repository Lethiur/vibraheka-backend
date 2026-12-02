using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Repositories;
using Microsoft.Extensions.Logging;
using Moq;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SubscriptionPlanRepositoryTest;

public abstract class GenericSubscriptionPlanRepositoryTest
{
    protected Mock<IDynamoDBContext> ContextMock = default!;
    protected Mock<IAmazonDynamoDB> DynamoDbClientMock = default!;
    protected Mock<ILogger<SubscriptionPlanRepository>> LoggerMock = default!;
    protected SubscriptionPlanRepository Repository = default!;

    [SetUp]
    public void SetUp()
    {
        ContextMock = new Mock<IDynamoDBContext>();
        DynamoDbClientMock = new Mock<IAmazonDynamoDB>();
        LoggerMock = new Mock<ILogger<SubscriptionPlanRepository>>();
        Repository = new SubscriptionPlanRepository(
            DynamoDbClientMock.Object,
            ContextMock.Object,
            new SubscriptionPlanEntityMapper(),
            LoggerMock.Object);
    }
}
