using System.ComponentModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.SellableItemPriceWriteAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class ActivateAndDeactivatePriceTest : GenericSellableItemPriceWriteAdapterTest
{
    [Test]
    [DisplayName("Should create conditional transactional update setting IsActive to 0 when deactivating price")]
    public void ShouldCreateConditionalUpdateSettingIsActiveToZeroWhenDeactivating()
    {
        SellableItemPriceEntity price = BuildDefaultSellableItemPriceEntity();

        ITransactionalWriteOperation result = Adapter.DeactivatePrice(price);

        TransactWriteMock.Verify(
            x => x.AddSaveItem(
                price.SellableItemPriceID,
                It.Is<Expression>(upd =>
                    upd.ExpressionStatement == "SET #isActive = :false" &&
                    upd.ExpressionAttributeNames["#isActive"] == nameof(SellableItemPriceDBModel.IsActive) &&
                    upd.ExpressionAttributeValues[":false"].AsPrimitive().Value.Equals("0")),
                It.Is<Expression>(cond =>
                    cond.ExpressionStatement == "attribute_exists(#pk)" &&
                    cond.ExpressionAttributeNames["#pk"] == nameof(SellableItemPriceDBModel.SellableItemPriceID))),
            Times.Once);

        Assert.That(result, Is.InstanceOf<DynamoTransactionalWriteOperation>());
        ContextMock.VerifyNoOtherCalls();
        TransactWriteMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should create conditional transactional update setting IsActive to 1 when activating price")]
    public void ShouldCreateConditionalUpdateSettingIsActiveToOneWhenActivating()
    {
        string priceId = "sip-activate-001";

        ITransactionalWriteOperation result = Adapter.ActivatePrice(priceId);

        TransactWriteMock.Verify(
            x => x.AddSaveItem(
                priceId,
                It.Is<Expression>(upd =>
                    upd.ExpressionStatement == "SET #isActive = :true" &&
                    upd.ExpressionAttributeNames["#isActive"] == nameof(SellableItemPriceDBModel.IsActive) &&
                    upd.ExpressionAttributeValues[":true"].AsPrimitive().Value.Equals("1")),
                It.Is<Expression>(cond =>
                    cond.ExpressionStatement == "attribute_exists(#pk)" &&
                    cond.ExpressionAttributeNames["#pk"] == nameof(SellableItemPriceDBModel.SellableItemPriceID))),
            Times.Once);

        Assert.That(result, Is.InstanceOf<DynamoTransactionalWriteOperation>());
        ContextMock.VerifyNoOtherCalls();
        TransactWriteMock.VerifyNoOtherCalls();
    }
}
