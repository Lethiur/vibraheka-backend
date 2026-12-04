using Amazon.SimpleSystemsManagement;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Stripe;
using Stripe.Checkout;
using VibraHeka.Domain.Common.Interfaces.Payments;
using VibraHeka.Domain.Entities;
using VibraHeka.Infrastructure.Entities;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.Repository;

/// <summary>
/// Provides the implementation for managing payment-related operations, such as initiating subscription payments,
/// retrieving subscription panel URLs, and querying order statuses for a user.
/// </summary>
public class PaymentsRepository(
    StripeConfig Config,
    AWSConfig awsConfig,
    IAmazonSimpleSystemsManagement systemsManagement,
    ILogger<PaymentsRepository> logger) : IPaymentRepository
{
    /// <summary>
    /// Initiates a payment process for a user's subscription.
    /// </summary>
    /// <param name="payer">
    ///     The user initiating the payment. Contains user-related details such as ID, email, and other relevant information.
    /// </param>
    /// <param name="cancellationToken">Token used to halt the operation mid way if needed</param>
    /// <returns>
    /// A task that represents the asynchronous operation, containing a result object with either
    /// the payment initiation URL as a string on success or an error message on failure.
    /// </returns>
    /// <exception cref="NotImplementedException">
    /// Thrown if the method has not been implemented.
    /// </exception>
    public async Task<Result<SubscriptionCheckoutSessionEntity>> InitiateSubscriptionPaymentAsync(UserEntity payer,
        CancellationToken cancellationToken)
    {
        try
        {
            string successUrl = await ResolveFrontendProfileUrlAsync(Config.PaymentSuccessUrl, cancellationToken);
            string cancelUrl = await ResolveFrontendProfileUrlAsync(Config.PaymentCancelUrl, cancellationToken);
            DateTime expirationDate = DateTime.UtcNow.AddHours(23);
            SessionCreateOptions options = new()
            {
                Mode = "subscription",
                Customer = payer.CustomerID,
                PaymentMethodTypes = Config.PaymentMethodsAccepted,
                LineItems =
                [
                    new SessionLineItemOptions { Price = Config.SubscriptionID, Quantity = 1 }
                ],
                SubscriptionData = new SessionSubscriptionDataOptions()
                {
                    TrialSettings = new SessionSubscriptionDataTrialSettingsOptions()
                    {
                        EndBehavior = new SessionSubscriptionDataTrialSettingsEndBehaviorOptions()
                        {
                            MissingPaymentMethod = "cancel"
                        }
                    },
                    TrialPeriodDays = Config.TrialPeriodInDays,
                },
                SuccessUrl = successUrl,
                CancelUrl = cancelUrl,
                ClientReferenceId = Guid.NewGuid().ToString(),
                PaymentMethodCollection = "always",
                ExpiresAt = expirationDate,
            };

            logger.LogInformation("Initiating Stripe subscription checkout session for user {UserId}", payer.Id);
            SessionService sessionService = new();
            Session? session = await sessionService.CreateAsync(options, cancellationToken: cancellationToken);

            if (session != null)
            {
                return new SubscriptionCheckoutSessionEntity
                {
                    ExpiresAt = session.ExpiresAt,
                    Url = session.Url,
                    PaymentSessionID = session.Id,
                    InternalPaymentID = session.ClientReferenceId,
                };
            }

            logger.LogError("Stripe error while initiating subscription payment, stripe session is NULL");
            return Result.Failure<SubscriptionCheckoutSessionEntity>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error while initiating subscription payment");
            return Result.Failure<SubscriptionCheckoutSessionEntity>(InfrastructureSubscriptionErrors.StripeError);
        }

        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while initiating subscription payment");
            return Result.Failure<SubscriptionCheckoutSessionEntity>(GenericPersistenceErrors.GeneralError);
        }
    }

    /// <summary>
    /// Retrieves the subscription panel URL for a user to manage their subscription details.
    /// </summary>
    /// <param name="payer">
    ///     The user for whom the subscription panel URL is being generated. Contains user data such as ID and email.
    /// </param>
    /// <param name="cancellationToken"></param>
    /// <returns>
    /// A task that represents the asynchronous operation. The result contains the subscription panel URL as a string on success
    /// or an error message on failure.
    /// </returns>
    /// <exception cref="StripeException">
    /// Thrown if there is an error while communicating with the Stripe API.
    /// </exception>
    public async Task<Result<string>> GetSubscriptionPanelUrlAsync(UserEntity payer,
        CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Getting subscription panel URL for user {UserId}", payer.Id);
            Stripe.BillingPortal.SessionCreateOptions options = new() { Customer = payer.CustomerID };
            Stripe.BillingPortal.SessionService sessionService = new();
            Stripe.BillingPortal.Session? session =
                await sessionService.CreateAsync(options, cancellationToken: cancellationToken);

            return session.Url;
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error getting the subscription");
            return Result.Failure<string>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while getting the subscription");
            return Result.Failure<string>(GenericPersistenceErrors.GeneralError);
        }
    }

    /// <summary>
    /// Registers a new customer within the payment system.
    /// </summary>
    /// <param name="user">
    /// The user entity containing details such as ID, email, and other personal information
    /// required for customer registration.
    /// </param>
    /// <param name="cancellationToken">
    /// A cancellation token that can be used to cancel the registration operation if necessary.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation, containing a result object with
    /// the customer registration ID as a string on success or an error message on failure.
    /// </returns>
    /// <exception cref="NotImplementedException">
    /// Thrown if the method has not been implemented.
    /// </exception>
    public async Task<Result<string>> RegisterCustomerAsync(UserEntity user, CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Registering customer against stripe with ID {UserId}", user.Id);
            CustomerService customerService = new();
            Customer customer = await customerService.CreateAsync(
                new CustomerCreateOptions
                {
                    Name = $"{user.FirstName} {user.MiddleName} {user.LastName}",
                    Phone = user.PhoneNumber,
                    Email = user.Email,
                    Metadata = new Dictionary<string, string> { { "userId", user.Id } },
                }, new RequestOptions { IdempotencyKey = $"create-customer:${user.Id}" },
                cancellationToken: cancellationToken);

            return customer.Id;
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error while creating the customer");
            return Result.Failure<string>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while creating the customer");
            return Result.Failure<string>(GenericPersistenceErrors.GeneralError);
        }
    }

    /// <summary>
    /// Cancels an active subscription for a specific user, setting it to terminate at the end of the current billing period.
    /// </summary>
    /// <param name="subscription">
    /// The subscription entity to be canceled. Includes details such as the external subscription ID necessary for identifying the subscription.
    /// </param>
    /// <param name="cancellationToken">
    /// A token used to cancel the operation if necessary.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation. Contains a result indicating success or failure of the cancellation process.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown if the user or subscription parameter is null.
    /// </exception>
    /// <exception cref="StripeException">
    /// Thrown if an error occurs while communicating with the Stripe payment gateway.
    /// </exception>
    public async Task<Result<Unit>> CancelSubscriptionForUser(SubscriptionEntity subscription,
        CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Cancelling subscription for user {UserId}", subscription.UserID);
            SubscriptionService service = new();

            await service.UpdateAsync(subscription.ExternalSubscriptionID,
                new SubscriptionUpdateOptions { CancelAtPeriodEnd = true }, cancellationToken: cancellationToken);

            return Unit.Value;
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error while cancelling the subscription");
            return Result.Failure<Unit>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while cancelling the subscription");
            return Result.Failure<Unit>(GenericPersistenceErrors.GeneralError);
        }
    }

    public async Task<Result<Unit>> ReactivateSubscriptionForUser(SubscriptionEntity entity,
        CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Reactivating subscription for user {UserId}", entity.UserID);
            SubscriptionService service = new();

            await service.UpdateAsync(entity.ExternalSubscriptionID,
                new SubscriptionUpdateOptions() { CancelAtPeriodEnd = false, }, cancellationToken: cancellationToken);

            return Unit.Value;
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error while reactivating the subscription");
            return Result.Failure<Unit>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while cancelling the subscription");
            return Result.Failure<Unit>(GenericPersistenceErrors.GeneralError);
        }
    }

    public async Task<Result<Unit>> CancelSubscriptionPayment(SubscriptionCheckoutSessionEntity entity,
        CancellationToken cancellationToken)
    {
        try
        {
            logger.LogInformation("Expiring Stripe checkout session {PaymentSessionID}", entity.PaymentSessionID);
            SessionService service = new();
            await service.ExpireAsync(entity.PaymentSessionID, cancellationToken: cancellationToken);
            logger.LogInformation("Subscription payment for session {PaymentSessionID} cancelled successfully", entity.PaymentSessionID);
            return Unit.Value;
        }
        catch (StripeException stripeEx)
        {
            logger.LogError(stripeEx, "Stripe error while expiring the checkout session in stripe");
            return Result.Failure<Unit>(InfrastructureSubscriptionErrors.StripeError);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while expiring the checkout session in stripe");
            return Result.Failure<Unit>(GenericPersistenceErrors.GeneralError);
        }
    }

    private async Task<string> ResolveFrontendProfileUrlAsync(string fallbackUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(awsConfig.SettingsNameSpace))
        {
            logger.LogWarning("AWS SettingsNameSpace is empty. Falling back to configured Stripe redirect URL.");
            return fallbackUrl;
        }

        string parameterName = $"{awsConfig.SettingsNameSpace}frontend/url";

        try
        {
            Amazon.SimpleSystemsManagement.Model.GetParameterResponse response = await systemsManagement.GetParameterAsync(
                new Amazon.SimpleSystemsManagement.Model.GetParameterRequest { Name = parameterName },
                cancellationToken);

            string? frontendBaseUrl = response.Parameter?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(frontendBaseUrl))
            {
                logger.LogWarning(
                    "SSM parameter {ParameterName} is empty. Falling back to configured Stripe redirect URL.",
                    parameterName);
                return fallbackUrl;
            }

            if (!Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out Uri? frontendUri))
            {
                logger.LogWarning(
                    "SSM parameter {ParameterName} does not contain a valid absolute URL. Falling back to configured Stripe redirect URL.",
                    parameterName);
                return fallbackUrl;
            }

            string frontendDomain = frontendUri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
            return $"{frontendDomain}/profile/me";
        }
        catch (Amazon.SimpleSystemsManagement.Model.ParameterNotFoundException ex)
        {
            logger.LogWarning(
                ex,
                "SSM parameter {ParameterName} was not found. Falling back to configured Stripe redirect URL.",
                parameterName);
            return fallbackUrl;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Could not resolve frontend URL from SSM parameter {ParameterName}. Falling back to configured Stripe redirect URL.",
                parameterName);
            return fallbackUrl;
        }
    }
}
