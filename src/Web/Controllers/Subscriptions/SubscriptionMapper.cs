using Riok.Mapperly.Abstractions;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Entities;
using VibraHeka.Web.Subscriptions;
using DomainOrderStatus = VibraHeka.Domain.Commerce.Enums.OrderStatus;
using DomainSubscriptionStatus = VibraHeka.Domain.Common.Enums.SubscriptionStatus;
using WebOrderStatus = VibraHeka.Web.Subscriptions.OrderStatus;
using WebSubscriptionStatus = VibraHeka.Web.Subscriptions.SubscriptionStatus;

namespace VibraHeka.Web.Controllers.Subscriptions;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SubscriptionMapper
{
    public partial SubscriptionResponse ToResponse(SubscriptionCheckoutSessionEntity entity);

    public partial SubscriptionDetailsResponse ToResponse(SubscriptionEntity entity);

    /// <summary>
    /// Maps only the subscription values required before an administrative update.
    /// </summary>
    [MapProperty(nameof(SubscriptionEntity.Status), nameof(AdminUserSubscriptionResponse.OrderStatus))]
    public partial AdminUserSubscriptionResponse ToAdminUserSubscriptionResponse(SubscriptionEntity entity);

    /// <summary>
    /// Converts domain subscription states by ordinal, including the API's historical "Trailing" label.
    /// </summary>
    [MapEnum(EnumMappingStrategy.ByValue)]
    private partial WebSubscriptionStatus ToResponse(DomainSubscriptionStatus status);

    /// <summary>
    /// Keeps order-state values aligned with the API enum by their defined ordinal.
    /// </summary>
    [MapEnum(EnumMappingStrategy.ByValue)]
    private partial WebOrderStatus ToResponse(DomainOrderStatus status);

    /// <summary>
    /// Converts the administrative API payload to a command, translating the API's historical
    /// "Trailing" enum member to the domain's "Trialing" member.
    /// </summary>
    public AdminUpdateUserSubscriptionCommand ToAdminUpdateCommand(
        string userId,
        AdminUpdateUserSubscriptionRequest request)
    {
        return new AdminUpdateUserSubscriptionCommand(
            userId,
            request.EndDate,
            MapSubscriptionStatus(request.SubscriptionStatus),
            MapOrderStatus(request.OrderStatus));
    }

    private DomainSubscriptionStatus? MapSubscriptionStatus(WebSubscriptionStatus? status)
    {
        // The API contract retains a historical spelling; map that defined value explicitly.
        return status switch
        {
            null => null,
            WebSubscriptionStatus.Created => DomainSubscriptionStatus.Created,
            WebSubscriptionStatus.Active => DomainSubscriptionStatus.Active,
            WebSubscriptionStatus.ToBeCancelled => DomainSubscriptionStatus.ToBeCancelled,
            WebSubscriptionStatus.Cancelled => DomainSubscriptionStatus.Cancelled,
            WebSubscriptionStatus.Inactive => DomainSubscriptionStatus.Inactive,
            WebSubscriptionStatus.Trailing => DomainSubscriptionStatus.Trialing,
            _ => (DomainSubscriptionStatus)(int)status
        };
    }

    private DomainOrderStatus? MapOrderStatus(WebOrderStatus? status)
    {
        // Keep matching enum members explicit so API/domain enum changes cannot silently drift.
        return status switch
        {
            null => null,
            WebOrderStatus.Draft => DomainOrderStatus.Draft,
            WebOrderStatus.PendingPayment => DomainOrderStatus.PendingPayment,
            WebOrderStatus.Paid => DomainOrderStatus.Paid,
            WebOrderStatus.PartiallyRefunded => DomainOrderStatus.PartiallyRefunded,
            WebOrderStatus.Refunded => DomainOrderStatus.Refunded,
            WebOrderStatus.Cancelled => DomainOrderStatus.Cancelled,
            WebOrderStatus.Failed => DomainOrderStatus.Failed,
            _ => (DomainOrderStatus)(int)status
        };
    }
}
