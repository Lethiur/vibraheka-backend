using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces.User;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Users.Errors;

namespace VibraHeka.Application.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Retrieves one bounded scan page containing users of every role and subscription state.
/// </summary>
public sealed class AdminGetUserSelectorsQueryHandler(
    IUserRepository userRepository,
    IUserContinuationTokenProtector tokenProtector)
    : IRequestHandler<AdminGetUserSelectorsQuery, Result<UserPage>>
{
    /// <summary>
    /// Validates any continuation token after admin authorization and delegates the bounded read to the user repository.
    /// </summary>
    public async Task<Result<UserPage>> Handle(
        AdminGetUserSelectorsQuery request,
        CancellationToken cancellationToken)
    {
        string? continuationKey = null;
        if (request.ContinuationToken is not null
            && !tokenProtector.TryUnprotect(request.ContinuationToken, out continuationKey))
        {
            return Result.Failure<UserPage>(UserErrors.InvalidContinuationToken);
        }

        return await userRepository.GetPageAsync(
            request.Limit,
            continuationKey,
            cancellationToken);
    }
}
