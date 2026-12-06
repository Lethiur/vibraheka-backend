using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Mvc;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Web.Catalog.Bundles.Controllers;

namespace VibraHeka.Web.Controllers.Catalog.Bundles;

/// <summary>
/// Administrative and public bundle endpoint implementing the OpenAPI-generated contract.
/// </summary>
public sealed class BundleController(IMediator mediator, BundleMapper mapper) : IBundleController
{
    /// <summary>
    /// Returns the response DTOs for the active catalog bundles.
    /// </summary>
    public override async Task<ActionResult<ICollection<BundleCatalogResponse>>> Get(
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyCollection<VibraHeka.Application.Catalog.Models.BundleCatalogResponse>> result =
            await mediator.Send(new GetBundlesQuery(), cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(result.Value.Select(mapper.ToResponse).ToList());
    }

    /// <summary>
    /// Creates a new sellable bundle with its own price and typed components.
    /// </summary>
    public override async Task<ActionResult<CreateBundleResponse>> Create(
        CreateBundleRequest body,
        CancellationToken cancellationToken = default)
    {
        if (body is null || body.Components is null)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = CatalogErrors.InvalidBundleComponents });
        }

        Result<string> result = await mediator.Send(mapper.ToCommand(body), cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(new CreateBundleResponse { Id = result.Value });
    }
}

