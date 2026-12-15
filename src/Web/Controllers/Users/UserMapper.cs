using Riok.Mapperly.Abstractions;
using VibraHeka.Application.Users.Commands.AdminCreateTherapist;
using VibraHeka.Application.Users.Commands.UpdateUserProfile;
using VibraHeka.Domain.Entities;
using VibraHeka.Web.Users;
using UserRole = VibraHeka.Web.Users.UserRole;


namespace VibraHeka.Web.Controllers.Users;

[Mapper]
public partial class UserMapper
{
    public partial UpdateUserProfileCommand ToUpdateProfileCommand(UpdateProfileRequest request);

    [MapValue(nameof(CreateTherapistCommand.Bio), "")]
    [MapValue(nameof(CreateTherapistCommand.ProfilePictureUrl), "")]
    public partial CreateTherapistCommand ToCreateTherapistCommand(CreateTherapistRequest request);

    [MapEnum(EnumMappingStrategy.ByValue)]
    private partial UserRole ToResponse(Domain.Entities.UserRole role);


    [MapperIgnoreSource(nameof(UserEntity.CustomerID))]
    [MapperIgnoreSource(nameof(UserEntity.ProfilePictureUrl))]
    [MapperIgnoreSource(nameof(UserEntity.Created))]
    [MapperIgnoreSource(nameof(UserEntity.CreatedBy))]
    [MapperIgnoreSource(nameof(UserEntity.LastModified))]
    [MapperIgnoreSource(nameof(UserEntity.LastModifiedBy))]
    public partial UserDTO ToUserDto(UserEntity entity);

    /// <summary>
    /// Maps the identity, contact, and subscription status fields exposed by the generated admin selector contract.
    /// </summary>
    public AdminUserSelectorDTO ToAdminUserSelectorDTO(AdminUserSummary summary)
    {
        return new AdminUserSelectorDTO
        {
            Id = summary.User.Id,
            Email = summary.User.Email,
            FirstName = summary.User.FirstName,
            LastName = summary.User.LastName,
            SubscriptionStatus = MapSubscriptionStatus(summary.SubscriptionStatus)
        };
    }

    private static AdminUserSelectorDTOSubscriptionStatus? MapSubscriptionStatus(
        Domain.Common.Enums.SubscriptionStatus? status)
    {
        // The API contract retains a historical spelling ("Trailing"); map that defined value explicitly.
        return status switch
        {
            null => null,
            Domain.Common.Enums.SubscriptionStatus.Created => AdminUserSelectorDTOSubscriptionStatus.Created,
            Domain.Common.Enums.SubscriptionStatus.Active => AdminUserSelectorDTOSubscriptionStatus.Active,
            Domain.Common.Enums.SubscriptionStatus.ToBeCancelled => AdminUserSelectorDTOSubscriptionStatus.ToBeCancelled,
            Domain.Common.Enums.SubscriptionStatus.Cancelled => AdminUserSelectorDTOSubscriptionStatus.Cancelled,
            Domain.Common.Enums.SubscriptionStatus.Inactive => AdminUserSelectorDTOSubscriptionStatus.Inactive,
            Domain.Common.Enums.SubscriptionStatus.Trialing => AdminUserSelectorDTOSubscriptionStatus.Trailing,
            _ => (AdminUserSelectorDTOSubscriptionStatus)(int)status
        };
    }


}
