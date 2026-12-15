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
    /// Maps only the identity and contact fields exposed by the generated admin selector contract.
    /// </summary>
    public AdminUserSelectorDTO ToAdminUserSelectorDTO(UserEntity entity)
    {
        return new AdminUserSelectorDTO
        {
            Id = entity.Id,
            Email = entity.Email,
            FirstName = entity.FirstName,
            LastName = entity.LastName
        };
    }


}
