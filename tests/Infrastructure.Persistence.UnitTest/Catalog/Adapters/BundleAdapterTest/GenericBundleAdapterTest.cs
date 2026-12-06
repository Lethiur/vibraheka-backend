using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Adapters;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Repositories;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleAdapterTest;

public abstract class GenericBundleAdapterTest
{
    protected Mock<IDynamoDBContext> ContextMock = default!;
    protected BundleAdapter Adapter = default!;

    [SetUp]
    public virtual void SetUp()
    {
        ContextMock = new Mock<IDynamoDBContext>();
        BundleRepository repository = new(
            ContextMock.Object,
            new Mock<IAmazonDynamoDB>().Object,
            new BundleEntityMapper(),
            new Mock<ILogger<BundleRepository>>().Object);
        Adapter = new BundleAdapter(repository);
    }
}
