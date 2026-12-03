using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Mvc;
using VibraHeka.Application.Catalog.Commands.AdminActivateProduct;
using VibraHeka.Application.Catalog.Commands.AdminDeactivateProduct;
using VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;
using VibraHeka.Application.Catalog.Queries.AdminGetAllSubscriptionPlans;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Web.Catalog.Subscriptions.Controllers;

namespace VibraHeka.Web.Controllers.Catalog.SubscriptionPlans;

/// <summary>
/// Controller responsible for handling subscription plan-related operations in the system.
/// This includes retrieving, creating, and manipulating subscription plans within the catalog.
/// </summary>
public class SubscriptionPlanController(IMediator mediator, SubscriptionPlanMapper mapper) : ISubscriptionPlanController
{
    /// <summary>
    /// Retrieves a list of subscription plans from the catalog.
    /// </summary>
    /// <param name="cancellationToken">
    /// A token that allows processing to be cancelled. The default value is <see cref="CancellationToken.None"/>.
    /// </param>
    /// <returns>
    /// An <see cref="ActionResult{T}"/> containing a <see cref="GetSubscriptionPlanResponse"/> if the operation succeeds,
    /// or a bad request response with error details if the operation fails.
    /// </returns>
    public override async Task<ActionResult<GetSubscriptionPlanResponse>> GetSubscriptionPlans(
        CancellationToken cancellationToken = default)
    {
        Result<IEnumerable<SubscriptionPlanEntity>>
            result = await mediator.Send(new GetAllSubscriptionPlansQuery(), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error is CatalogErrors.SubscriptionPlanNotFound or CatalogErrors.SellableItemNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(new GetSubscriptionPlanResponse { Plans = [.. result.Value.Select(mapper.ToResponse)] });
    }


    /// <summary>
    /// Creates a new subscription plan based on the request data provided.
    /// </summary>
    /// <param name="body">
    /// The data required to create a subscription plan, encapsulated in the <see cref="CreateSubscriptionPlanRequest"/> object.
    /// </param>
    /// <param name="cancellationToken">
    /// A token that allows the operation to be cancelled. The default value is <see cref="CancellationToken.None"/>.
    /// </param>
    /// <returns>
    /// An <see cref="ActionResult{T}"/> containing a <see cref="CreateSubscriptionPlanResponse"/> if the operation succeeds,
    /// or a bad request response with error details if the operation fails.
    /// </returns>
    public override async Task<ActionResult<CreateSubscriptionPlanResponse>> CreateSubscriptionPlan(
        CreateSubscriptionPlanRequest body,
        CancellationToken cancellationToken = default)
    {
        Result<string> result = await mediator.Send(mapper.ToCommand(body), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error is CatalogErrors.SubscriptionPlanNotFound or CatalogErrors.SellableItemNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return Ok(new CreateSubscriptionPlanResponse { Id = Guid.Parse(result.Value) });
    }

    /// <summary>
    /// Updates the visibility status of a subscription plan.
    /// </summary>
    /// <param name="body">The request containing the subscription plan ID and desired visibility state.</param>
    /// <param name="cancellationToken">A token that allows the operation to be cancelled.</param>
    /// <returns>204 NoContent on success, 404 NotFound, or 400 BadRequest.</returns>
    public override async Task<IActionResult> ChangeSubscriptionPlanVisibility(
        ModifySubscriptionPlanVisibilityRequest body,
        CancellationToken cancellationToken = default)
    {
        Result<Unit> result = body.Visible
            ? await mediator.Send(
                new AdminActivateProductCommand(ProductType.SubscriptionPlan, body.SubscriptionPlanId.ToString()),
                cancellationToken)
            : await mediator.Send(
                new AdminDeActivateProductCommand(ProductType.SubscriptionPlan, body.SubscriptionPlanId.ToString()),
                cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == CatalogErrors.SubscriptionPlanNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return NoContent();
    }

    /// <summary>
    /// Updates the details of an existing subscription plan. Only administrators can perform this action.
    /// </summary>
    /// <param name="subscriptionPlanId">The unique identifier of the subscription plan to update.</param>
    /// <param name="body">The updated subscription plan details.</param>
    /// <param name="cancellationToken">A token that allows the operation to be cancelled.</param>
    /// <returns>204 NoContent on success, 404 NotFound, or 400 BadRequest.</returns>
    public override async Task<IActionResult> UpdateSubscriptionPlan(
        Guid subscriptionPlanId,
        UpdateSubscriptionPlanRequest body,
        CancellationToken cancellationToken = default)
    {
        AdminUpdateSubscriptionPlanCommand command = mapper.ToUpdateCommand(subscriptionPlanId.ToString(), body);
        Result<Unit> result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == CatalogErrors.SubscriptionPlanNotFound)
            {
                return NotFound();
            }

            return BadRequest(new BadRequestResponse { ErrorCode = result.Error });
        }

        return NoContent();
    }


}
