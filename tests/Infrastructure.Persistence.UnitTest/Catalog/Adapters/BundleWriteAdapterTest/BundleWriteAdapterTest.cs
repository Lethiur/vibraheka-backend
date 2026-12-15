using System.ComponentModel;
using System.Globalization;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Catalog.Adapters;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.BundleWriteAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class BundleWriteAdapterTest
{
    private Mock<IDynamoDBContext> ContextMock = default!;
    private Mock<ITransactWrite<BundleDBModel>> TransactWriteMock = default!;
    private BundleWriteAdapter Adapter = default!;

    [SetUp]
    public void SetUp()
    {
        ContextMock = new Mock<IDynamoDBContext>();
        TransactWriteMock = new Mock<ITransactWrite<BundleDBModel>>();
        ContextMock
            .Setup(context => context.CreateTransactWrite<BundleDBModel>())
            .Returns(TransactWriteMock.Object);

        Adapter = new BundleWriteAdapter(new BundleEntityMapper(), ContextMock.Object);
    }

    [Test]
    [DisplayName("Should map BundleEntity to BundleDBModel and add save item on CreateBundle")]
    public void ShouldMapAndAddSaveItemOnCreateBundle()
    {
        DateTimeOffset now = new(2026, 12, 14, 17, 0, 0, TimeSpan.Zero);
        BundleEntity bundle = new()
        {
            BundleID = "bundle-001",
            Name = "Starter bundle",
            Description = "Starter bundle description",
            IsActive = true,
            Created = now,
            CreatedBy = "admin-001",
            LastModified = now,
            LastModifiedBy = "admin-001",
            Items =
            [
                new BundleItemEntity
                {
                    BundleItemID = "item-001",
                    BundleID = "bundle-001",
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    Quantity = 2,
                    Created = now,
                    CreatedBy = "admin-001",
                    LastModified = now,
                    LastModifiedBy = "admin-001"
                }
            ]
        };

        ITransactionalWriteOperation operation = Adapter.CreateBundle(bundle);

        TransactWriteMock.Verify(
            tx => tx.AddSaveItem(It.Is<BundleDBModel>(model =>
                model.BundleID == "bundle-001" &&
                model.Name == "Starter bundle" &&
                model.Description == "Starter bundle description" &&
                model.IsActive &&
                model.Created == now &&
                model.CreatedBy == "admin-001" &&
                model.LastModified == now &&
                model.LastModifiedBy == "admin-001" &&
                model.Items.Count == 1 &&
                model.Items[0].ReferenceID == "recording-001" &&
                model.Items[0].ProductType == ProductType.DigitalRecording &&
                model.Items[0].Quantity == 2)),
            Times.Once);
        Assert.That(operation, Is.InstanceOf<DynamoTransactionalWriteOperation>());
        Assert.That(((DynamoTransactionalWriteOperation)operation).Item, Is.SameAs(TransactWriteMock.Object));
        ContextMock.Verify(context => context.CreateTransactWrite<BundleDBModel>(), Times.Once);
        ContextMock.VerifyNoOtherCalls();
        TransactWriteMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should build conditional partial update expression with serialized items on UpdateBundle")]
    public void ShouldBuildConditionalPartialUpdateExpressionOnUpdateBundle()
    {
        DateTimeOffset now = new(2026, 12, 14, 17, 15, 0, TimeSpan.Zero);
        BundleEntity bundle = new()
        {
            BundleID = "bundle-001",
            Name = "Updated bundle",
            Description = "Updated bundle description",
            IsActive = false,
            Created = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CreatedBy = "creator-001",
            LastModified = now,
            LastModifiedBy = "editor-001",
            Items =
            [
                new BundleItemEntity
                {
                    BundleItemID = "item-001",
                    BundleID = "bundle-001",
                    ReferenceID = "event-001",
                    ProductType = ProductType.Event,
                    Quantity = 3,
                    Created = now,
                    CreatedBy = "editor-001",
                    LastModified = now,
                    LastModifiedBy = "editor-001"
                },
                new BundleItemEntity
                {
                    BundleItemID = "item-002",
                    BundleID = "bundle-001",
                    ReferenceID = "plan-001",
                    ProductType = ProductType.SubscriptionPlan,
                    Quantity = 1,
                    Created = DateTimeOffset.MinValue,
                    CreatedBy = null!,
                    LastModified = DateTimeOffset.MinValue,
                    LastModifiedBy = null!
                }
            ]
        };

        Expression? capturedCondition = null;
        Expression? capturedUpdate = null;
        TransactWriteMock
            .Setup(tx => tx.AddSaveItem(
                "bundle-001",
                It.IsAny<Expression>(),
                It.IsAny<Expression>()))
            .Callback<object, Expression, Expression>((_, update, condition) =>
            {
                capturedUpdate = update;
                capturedCondition = condition;
            });

        ITransactionalWriteOperation operation = Adapter.UpdateBundle(bundle);

        Assert.That(operation, Is.InstanceOf<DynamoTransactionalWriteOperation>());
        Assert.That(((DynamoTransactionalWriteOperation)operation).Item, Is.SameAs(TransactWriteMock.Object));
        Assert.That(capturedCondition, Is.Not.Null);
        Assert.That(capturedCondition!.ExpressionStatement, Is.EqualTo("attribute_exists(#pk)"));
        Assert.That(capturedCondition.ExpressionAttributeNames["#pk"], Is.EqualTo(nameof(BundleDBModel.BundleID)));

        Assert.That(capturedUpdate, Is.Not.Null);
        Assert.That(capturedUpdate!.ExpressionStatement,
            Is.EqualTo(
                "SET #name = :name, #description = :description, #items = :items, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy"));
        Assert.That(capturedUpdate.ExpressionStatement, Does.Not.Contain("IsActive"));
        Assert.That(capturedUpdate.ExpressionStatement, Does.Not.Contain("Created"));
        Assert.That(capturedUpdate.ExpressionAttributeNames["#name"], Is.EqualTo(nameof(BundleDBModel.Name)));
        Assert.That(capturedUpdate.ExpressionAttributeNames["#description"],
            Is.EqualTo(nameof(BundleDBModel.Description)));
        Assert.That(capturedUpdate.ExpressionAttributeNames["#items"], Is.EqualTo(nameof(BundleDBModel.Items)));
        Assert.That(capturedUpdate.ExpressionAttributeNames["#lastModified"],
            Is.EqualTo(nameof(BundleDBModel.LastModified)));
        Assert.That(capturedUpdate.ExpressionAttributeNames["#lastModifiedBy"],
            Is.EqualTo(nameof(BundleDBModel.LastModifiedBy)));

        Assert.That(((Primitive)capturedUpdate.ExpressionAttributeValues[":name"]).AsString(),
            Is.EqualTo("Updated bundle"));
        Assert.That(((Primitive)capturedUpdate.ExpressionAttributeValues[":description"]).AsString(),
            Is.EqualTo("Updated bundle description"));
        Assert.That(((Primitive)capturedUpdate.ExpressionAttributeValues[":lastModified"]).AsString(),
            Is.EqualTo(now.ToString("O", CultureInfo.InvariantCulture)));
        Assert.That(((Primitive)capturedUpdate.ExpressionAttributeValues[":lastModifiedBy"]).AsString(),
            Is.EqualTo("editor-001"));

        DynamoDBList itemsList = (DynamoDBList)capturedUpdate.ExpressionAttributeValues[":items"];
        Assert.That(itemsList.Entries, Has.Count.EqualTo(2));

        Document firstDoc = itemsList.Entries[0].AsDocument();
        Assert.That(firstDoc[nameof(BundleItemDBModel.BundleItemID)].AsString(), Is.EqualTo("item-001"));
        Assert.That(firstDoc[nameof(BundleItemDBModel.BundleID)].AsString(), Is.EqualTo("bundle-001"));
        Assert.That(firstDoc[nameof(BundleItemDBModel.ReferenceID)].AsString(), Is.EqualTo("event-001"));
        Assert.That(firstDoc[nameof(BundleItemDBModel.ProductType)].AsString(), Is.EqualTo(nameof(ProductType.Event)));
        Assert.That(firstDoc[nameof(BundleItemDBModel.Quantity)].AsInt(), Is.EqualTo(3));
        Assert.That(((Primitive)firstDoc[nameof(BundleItemDBModel.Quantity)]).Type,
            Is.EqualTo(DynamoDBEntryType.Numeric));
        Assert.That(firstDoc[nameof(BundleItemDBModel.Created)].AsString(),
            Is.EqualTo(now.ToString("O", CultureInfo.InvariantCulture)));
        Assert.That(firstDoc[nameof(BundleItemDBModel.CreatedBy)].AsString(), Is.EqualTo("editor-001"));
        Assert.That(firstDoc[nameof(BundleItemDBModel.LastModified)].AsString(),
            Is.EqualTo(now.ToString("O", CultureInfo.InvariantCulture)));
        Assert.That(firstDoc[nameof(BundleItemDBModel.LastModifiedBy)].AsString(), Is.EqualTo("editor-001"));

        Document secondDoc = itemsList.Entries[1].AsDocument();
        Assert.That(secondDoc[nameof(BundleItemDBModel.Created)], Is.InstanceOf<DynamoDBNull>());
        Assert.That(secondDoc[nameof(BundleItemDBModel.LastModified)], Is.InstanceOf<DynamoDBNull>());
        Assert.That(secondDoc[nameof(BundleItemDBModel.CreatedBy)].AsString(), Is.EqualTo(string.Empty));
        Assert.That(secondDoc[nameof(BundleItemDBModel.LastModifiedBy)].AsString(), Is.EqualTo(string.Empty));

        ContextMock.Verify(context => context.CreateTransactWrite<BundleDBModel>(), Times.Once);
        TransactWriteMock.Verify(
            tx => tx.AddSaveItem("bundle-001", It.IsAny<Expression>(), It.IsAny<Expression>()),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
        TransactWriteMock.VerifyNoOtherCalls();
    }
}
