using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.Services;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class BundleComponentValidationServiceTest
{
    private Mock<ISellableItemPort> SellableItemPortMock = default!;
    private Mock<ILogger<BundleComponentValidationService>> LoggerMock = default!;
    private BundleComponentValidationService Service = default!;

    [SetUp]
    public void SetUp()
    {
        SellableItemPortMock = new Mock<ISellableItemPort>();
        LoggerMock = new Mock<ILogger<BundleComponentValidationService>>();
        Service = new BundleComponentValidationService(SellableItemPortMock.Object, LoggerMock.Object);
    }

    [Test]
    [DisplayName("Should validate active typed references and deduplicate repeated component references")]
    public async Task ShouldSucceedAndDeduplicateActiveTypedReferences()
    {
        BundleComponentInput[] components =
        [
            new("shared-reference", ProductType.DigitalRecording, 1),
            new("shared-reference", ProductType.DigitalRecording, 2),
            new("shared-reference", ProductType.Event, 1)
        ];

        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[]
                    {
                        new ProductReference(ProductType.DigitalRecording, "shared-reference"),
                        new ProductReference(ProductType.Event, "shared-reference")
                    })),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-rec",
                    ReferenceID = "shared-reference",
                    ProductType = ProductType.DigitalRecording,
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "sellable-evt",
                    ReferenceID = "shared-reference",
                    ProductType = ProductType.Event,
                    IsActive = true
                }
            ]));

        Result<Unit> result = await Service.ValidateActiveComponentsAsync(components, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs => refs.Count == 2),
                CancellationToken.None),
            Times.Once);
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate port error when sellable item lookup fails")]
    public async Task ShouldPropagatePortFailure()
    {
        BundleComponentInput[] components =
        [
            new("recording-001", ProductType.DigitalRecording, 1)
        ];

        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                CatalogErrors.FailedToQuerySellableItem));

        Result<Unit> result = await Service.ValidateActiveComponentsAsync(components, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySellableItem));
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[] { new ProductReference(ProductType.DigitalRecording, "recording-001") })),
                CancellationToken.None),
            Times.Once);
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-001 when any component sellable is missing")]
    public async Task ShouldReturnNotFoundWhenSellableIsMissing()
    {
        BundleComponentInput[] components =
        [
            new("recording-001", ProductType.DigitalRecording, 1),
            new("event-001", ProductType.Event, 1)
        ];

        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-rec",
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    IsActive = true
                }
            ]));

        Result<Unit> result = await Service.ValidateActiveComponentsAsync(components, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        LoggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("event-001")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Test]
    [DisplayName("Should return CAT-001 when any component sellable is inactive")]
    public async Task ShouldReturnNotFoundWhenSellableIsInactive()
    {
        BundleComponentInput[] components =
        [
            new("recording-001", ProductType.DigitalRecording, 1),
            new("event-001", ProductType.Event, 1)
        ];

        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-rec",
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "sellable-evt",
                    ReferenceID = "event-001",
                    ProductType = ProductType.Event,
                    IsActive = false
                }
            ]));

        Result<Unit> result = await Service.ValidateActiveComponentsAsync(components, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        LoggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) =>
                    v.ToString()!.Contains("sellable-evt") &&
                    v.ToString()!.Contains("event-001")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
