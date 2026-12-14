using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using VibraHeka.Application.Catalog.Commands.AdminActivateProduct;
using VibraHeka.Application.Catalog.Commands.AdminDeactivateProduct;
using VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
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
        Result<IReadOnlyCollection<CatalogBundle>> result =
            await mediator.Send(new GetBundlesQuery(), cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(result.Value.Select(mapper.ToResponse).ToList());
    }

    /// <summary>
    /// Returns all active and inactive catalog bundles for administrative management.
    /// </summary>
    public override async Task<ActionResult<AdminGetBundlesResponse>> AdminGetAll(
        CancellationToken cancellationToken = default)
    {
        Result<IEnumerable<BundleEntity>> result =
            await mediator.Send(new AdminGetAllBundlesQuery(), cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(new AdminGetBundlesResponse
        {
            Bundles = [.. result.Value.Select(mapper.ToAdminResponse)]
        });
    }

    /// <summary>
    /// Creates a new sellable bundle with its own price and typed components.
    /// </summary>
    public override async Task<ActionResult<CreateBundleResponse>> Create(
        CreateBundleRequest body,
        CancellationToken cancellationToken = default)
    {
        if (body is null || body.Components is null || !ModelState.IsValid)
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

    /// <summary>
    /// Activates or deactivates an existing catalog bundle.
    /// </summary>
    public override async Task<IActionResult> ChangeVisibility(
        ModifyBundleVisibilityRequest body,
        CancellationToken cancellationToken = default)
    {
        if (body is null || !ModelState.IsValid)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = CatalogErrors.InvalidProductId });
        }

        Result<Unit> result = body.Visible
            ? await mediator.Send(
                new AdminActivateProductCommand(ProductType.Bundle, body.BundleId.ToString()),
                cancellationToken)
            : await mediator.Send(
                new AdminDeActivateProductCommand(ProductType.Bundle, body.BundleId.ToString()),
                cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error == CatalogErrors.BundleNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return NoContent();
    }

    /// <summary>
    /// Updates an existing bundle name, description and components.
    /// </summary>
    public override async Task<IActionResult> Update(
        Guid bundleId,
        UpdateBundleRequest body,
        CancellationToken cancellationToken = default)
    {
        if (body is null || body.Components is null || !ModelState.IsValid)
        {
            return BadRequest(new BadRequestResponse { ErrorCode = CatalogErrors.InvalidBundleComponents });
        }

        AdminUpdateBundleCommand command = mapper.ToUpdateCommand(bundleId.ToString(), body);
        Result<Unit> result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error == CatalogErrors.BundleNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return NoContent();
    }

    /// <summary>
    /// Deletes an existing catalog bundle by its unique identifier.
    /// </summary>
    public override async Task<IActionResult> Delete(
        Guid bundleId,
        CancellationToken cancellationToken = default)
    {
        Result<Unit> result = await mediator.Send(
            new AdminDeleteBundleCommand(bundleId.ToString()),
            cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error == CatalogErrors.BundleNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return NoContent();
    }
}

