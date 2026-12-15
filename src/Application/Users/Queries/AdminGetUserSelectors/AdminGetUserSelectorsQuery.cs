using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Requests a bounded page of users for the administrative user list.
/// </summary>
public sealed record AdminGetUserSelectorsQuery(
    int Limit,
    string? ContinuationToken,
    bool HasInvalidLimit = false,
    string? Search = null)
    : IRequest<Result<AdminUserPage>>, IRequireAdmin;
