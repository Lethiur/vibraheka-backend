using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Repositories;
using Microsoft.Extensions.Logging;
using Moq;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.BundleRepositoryTest;

public abstract class GenericBundleRepositoryTest
{
    protected Mock<IDynamoDBContext> ContextMock = default!;
    protected Mock<IAmazonDynamoDB> DynamoDbClientMock = default!;
    protected Mock<ILogger<BundleRepository>> LoggerMock = default!;
    protected BundleRepository Repository = default!;

    [SetUp]
    public virtual void SetUp()
    {
        ContextMock = new Mock<IDynamoDBContext>();
        DynamoDbClientMock = new Mock<IAmazonDynamoDB>();
        LoggerMock = new Mock<ILogger<BundleRepository>>();
        Repository = new BundleRepository(
            ContextMock.Object,
            DynamoDbClientMock.Object,
            new BundleEntityMapper(),
            LoggerMock.Object);
    }
}
