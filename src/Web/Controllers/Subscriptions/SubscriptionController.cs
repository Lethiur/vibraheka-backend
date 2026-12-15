using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Mvc;
using VibraHeka.Application.Subscriptions.Commands.AddSubscription;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Application.Subscriptions.Commands.CancelSubscription;
using VibraHeka.Application.Subscriptions.Commands.ReactivateSubscription;
using VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;
using VibraHeka.Application.Subscriptions.Queries.GetSubscriptionDetails;
using VibraHeka.Application.Subscriptions.Queries.GetSubscriptionPortalUrl;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using VibraHeka.Web.Subscriptions;

namespace VibraHeka.Web.Controllers.Subscriptions;

public class SubscriptionController(
    IMediator mediator,
    SubscriptionMapper mapper,
    ILogger<SubscriptionController> logger) : ISubscriptionsController
{
    /// <summary>
    /// Creates a new subscription for the current user.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>An <see cref="ActionResult{SubscriptionResponse}"/> containing the subscription creation details if successful, or an error response if the operation fails.</returns>
    public override async Task<ActionResult<SubscriptionResponse>> Subscribe(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Subscription created successfully");
        AddSubscriptionCommand command = new();
        Result<SubscriptionCheckoutSessionEntity> result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            logger.LogError("Subscription creation failed: {Error}", result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new OkObjectResult(mapper.ToResponse(result.Value));
    }

    /// <summary>
    /// Retrieves the subscription status for the current user.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>An <see cref="ActionResult{SubscriptionDetailsResponse}"/> containing the subscription status if successful, or an error response if the operation fails.</returns>
    public async override Task<ActionResult<SubscriptionDetailsResponse>> GetSubscriptionStatus(CancellationToken cancellationToken = default)
    {
        GetSubscriptionDetailsQuery query = new();
        Result<SubscriptionEntity> result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
        {
            logger.LogError("Failed to retrieve subscription details: {Error}", result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new OkObjectResult(mapper.ToResponse(result.Value));
    }

    /// <summary>
    /// Cancels the current user's subscription.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>An <see cref="IActionResult"/> indicating the result of the operation.</returns>
    public override async Task<IActionResult> CancelSubscription(CancellationToken cancellationToken = default)
    {
        CancelSubscriptionCommand command = new();

        Result<Unit> result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            logger.LogError("Subscription cancellation failed: {Error}", result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new NoContentResult();
    }

    /// <summary>
    /// Reactivates a previously canceled subscription for the current user.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>An <see cref="IActionResult"/> indicating the result of the operation.</returns>
    public override async Task<IActionResult> ReactivateSubscription(CancellationToken cancellationToken = default)
    {
        ReactivateSubscriptionCommand command = new();
        Result<Unit> result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            logger.LogError("Subscription reactivation failed: {Error}", result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new NoContentResult();
    }

    /// <summary>
    /// Updates the end date and statuses on the existing subscription row for a user.
    /// The administrative command is authorized by the MediatR admin pipeline and does not call Stripe.
    /// </summary>
    /// <param name="userId">The user whose subscription record is to be updated.</param>
    /// <param name="body">The replacement end date and subscription/order statuses.</param>
    /// <param name="cancellationToken">A token that allows the operation to be cancelled.</param>
    /// <returns>204 NoContent on success, 404 when no subscription exists, or 400 on failure.</returns>
    public override async Task<IActionResult> AdminUpdateUserSubscription(
        string userId,
        AdminUpdateUserSubscriptionRequest? body,
        CancellationToken cancellationToken = default)
    {
        // Route null or invalid payloads through MediatR so admin authorization runs before validation.
        AdminUpdateUserSubscriptionCommand command = body is null || !ModelState.IsValid
            ? new AdminUpdateUserSubscriptionCommand(userId, null, null, null)
            : mapper.ToAdminUpdateCommand(userId, body);

        Result<Unit> result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error == SubscriptionErrors.NoSubscriptionFound)
            {
                return new NotFoundResult();
            }

            logger.LogWarning("Administrative subscription update failed for user {UserId}: {Error}",
                userId,
                result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new NoContentResult();
    }

    /// <summary>
    /// Retrieves the minimal subscription details needed before an administrative update.
    /// </summary>
    /// <param name="userId">The user whose subscription is to be inspected.</param>
    /// <param name="cancellationToken">A token that allows the operation to be cancelled.</param>
    /// <returns>The minimal subscription response, 404 when no subscription exists, or a coded bad-request response.</returns>
    public override async Task<ActionResult<AdminUserSubscriptionResponse>> AdminGetUserSubscription(
        string userId,
        CancellationToken cancellationToken = default)
    {
        Result<SubscriptionEntity> result =
            await mediator.Send(new AdminGetUserSubscriptionQuery(userId), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error == SubscriptionErrors.NoSubscriptionFound)
            {
                return new NotFoundResult();
            }

            logger.LogWarning(
                "Administrative subscription lookup failed for user {UserId}: {Error}",
                userId,
                result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new OkObjectResult(mapper.ToAdminUserSubscriptionResponse(result.Value));
    }

    /// <summary>
    /// Retrieves the subscription portal URL for the current user, allowing them to manage their subscription settings.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>An <see cref="ActionResult{SubscriptionPortalResponse}"/> containing the subscription portal URL if successful, or an error response if the operation fails.</returns>
    public override async Task<ActionResult<SubscriptionPortalResponse>> GetSubscriptionPortal(CancellationToken cancellationToken = default)
    {
        GetSubscriptionPortalQuery query = new();
        Result<string> result = await mediator.Send(query, cancellationToken);
        if (result.IsFailure)
        {
            logger.LogError("Failed to retrieve subscription details: {Error}", result.Error);
            return new BadRequestObjectResult(new BadRequestResponse { ErrorCode = result.Error });
        }

        return new OkObjectResult(new SubscriptionPortalResponse { Url = result.Value });
    }
}
