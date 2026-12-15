using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Microsoft.Extensions.Logging;
using Moq;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace VibraHeka.Infrastructure.UnitTests.Persistence.Repository.UserRepositoryTest;

public abstract class GenericUserRepositoryTest
{

    protected Mock<IDynamoDBContext> ContextMock;
    protected Mock<IAmazonDynamoDB> ClientMock;
    protected Mock<ILogger<UserRepository>> LoggerMock;
    protected Mock<ITable> TableMock;
    protected UserRepository Repository;

    [SetUp]
    public void SetUp()
    {
        ContextMock = new Mock<IDynamoDBContext>();
        ClientMock = new Mock<IAmazonDynamoDB>();
        LoggerMock = new Mock<ILogger<UserRepository>>();
        TableMock = new Mock<ITable>();

        Repository = new UserRepository(ContextMock.Object, ClientMock.Object, LoggerMock.Object);
    }

    /// <summary>
    /// Configures the DynamoDB table metadata needed when a bounded scan is issued.
    /// </summary>
    protected void SetupScanTable()
    {
        TableMock.Setup(table => table.TableName).Returns("Users-Profiles");
        ContextMock
            .Setup(context => context.GetTargetTable<UserDBModel>())
            .Returns(TableMock.Object);
    }

    /// <summary>
    /// Creates a mapped persistence model for scan-response tests.
    /// </summary>
    protected UserDBModel BuildUserModel(string userId)
    {
        return new UserDBModel
        {
            Id = userId,
            Email = $"{userId}@example.com",
            FirstName = "Page",
            LastName = "User"
        };
    }

    /// <summary>
    /// Verifies the common information-level entry emitted after a successful scan page.
    /// </summary>
    protected void VerifyInformationLog()
    {
        LoggerMock.Verify(
            logger => logger.Log<It.IsAnyType>(
                It.Is<LogLevel>(level => level == LogLevel.Information),
                It.Is<EventId>(eventId => eventId.Id == 0),
                It.Is<It.IsAnyType>((state, _) =>
                    state.ToString() != null
                    && state.ToString()!.Contains("ScanPageAsync returned", StringComparison.Ordinal)),
                It.Is<Exception?>(exception => exception == null),
                It.Is<Func<It.IsAnyType, Exception?, string>>((formatter, _) => formatter != null)),
            Times.Once,
            "Expected one informational log describing the completed DynamoDB page scan.");
    }

    /// <summary>
    /// Verifies the generic repository logs the original AWS exception with its error entry.
    /// </summary>
    protected void VerifyErrorLog(AmazonDynamoDBException expectedException)
    {
        LoggerMock.Verify(
            logger => logger.Log<It.IsAnyType>(
                It.Is<LogLevel>(level => level == LogLevel.Error),
                It.Is<EventId>(eventId => eventId.Id == 0),
                It.Is<It.IsAnyType>((state, _) =>
                    state.ToString() == "Error occurred while executing repository operation"),
                It.Is<Exception?>(exception => ReferenceEquals(exception, expectedException)),
                It.Is<Func<It.IsAnyType, Exception?, string>>((formatter, _) => formatter != null)),
            Times.Once,
            "Expected the original AWS exception to be logged exactly once as a persistence error.");
    }
}
