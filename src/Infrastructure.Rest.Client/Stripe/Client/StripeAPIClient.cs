using System.Diagnostics;
using CSharpFunctionalExtensions;
using Infrastructure.Rest.Client.Stripe.Enums;
using Infrastructure.Rest.Client.Stripe.Errors;
using Infrastructure.Rest.Client.Stripe.Models;
using MediatR;
using Microsoft.Extensions.Logging;
using Stripe;
using Stripe.Checkout;

namespace Infrastructure.Rest.Client.Stripe.Client;

public class StripeAPIClient(ILogger<StripeAPIClient> logger)
{
    /// <summary>
    /// Registers a new customer in the Stripe system and returns the created customer ID.
    /// </summary>
    /// <param name="request">The customer details required for registration, including email, name, phone number, and user ID.</param>
    /// <param name="token">A token to observe cancellation requests.</param>
    /// <returns>A result object containing the Stripe customer ID if the registration is successful; otherwise, an error message.</returns>
    public async Task<Result<string>> RegisterCustomerAsync(RegisterCustomerRequest request, CancellationToken token)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            logger.LogInformation("Registering new customer with email {Email} and userID {UserID}", request.Email,
                request.UserID);
            CustomerService customerService = new();
            Customer customer = await customerService.CreateAsync(
                new CustomerCreateOptions
                {
                    Email = request.Email,
                    Name = $"{request.FirstName} {request.LastName}",
                    Phone = request.PhoneNumber,
                    Metadata = new Dictionary<string, string> { { "UserID", request.UserID } }
                }, cancellationToken: token);

            stopwatch.Stop();
            logger.LogInformation("Registered Stripe customer {CustomerId} for userID {UserID} in {ElapsedMs}ms",
                customer.Id, request.UserID, stopwatch.ElapsedMilliseconds);
            return customer.Id;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Unexpected error while creating the customer after {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
            return Result.Failure<string>(StripeErrors.FailedToCreateCustomer);
        }
    }

    /// <summary>
    /// Creates a new product and associated price in the Stripe system.
    /// </summary>
    /// <param name="request">The details required for product and price creation, including product name, description, currency, price in cents, and metadata.</param>
    /// <param name="token">A token to observe cancellation requests.</param>
    /// <returns>A result object containing the created product ID and price ID if the operation is successful; otherwise, an error message.</returns>
    public async Task<Result<CreateProductAndPriceResponse>> CreateProductAndPriceAsync(
        CreateProductAndPriceRequest request,
        CancellationToken token)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            logger.LogInformation("Creating Stripe product {ProductName} with price {PriceInCents} {Currency}",
                request.Name, request.PriceInCents, request.Currency);
            ProductService productService = new();
            ProductCreateOptions productCreateOptions = new()
            {
                Name = request.Name,
                Description = request.Description,
                Metadata = request.Metadata
            };

            Product product = await productService.CreateAsync(productCreateOptions, cancellationToken: token);
            CreatePriceRequest priceCreateOptions = new()
            {
                Currency = request.Currency,
                Metadata = request.Metadata,
                PriceInCents = request.PriceInCents,
                ProductID = product.Id,
                PaymentRecurringOptions = request.PaymentRecurringOptions
            };

            Result<string> priceResult = await AddPriceToProduct(priceCreateOptions, token);
            stopwatch.Stop();
            if (priceResult.IsSuccess)
            {
                logger.LogInformation("Created Stripe product {ProductId} and price {PriceId} in {ElapsedMs}ms",
                    product.Id, priceResult.Value, stopwatch.ElapsedMilliseconds);
            }
            else
            {
                Result<Unit> compensationResult = await DeleteProductAsync(product.Id, token);
                if (compensationResult.IsFailure)
                {
                    logger.LogError("Failed to compensate Stripe product {ProductId} after price creation failed: {Error}",
                        product.Id, compensationResult.Error);
                }
            }

            return priceResult.Map(priceID => new CreateProductAndPriceResponse()
            {
                ProductID = product.Id,
                PriceID = priceID
            });
        }
        catch (StripeException stripeEx)
        {
            stopwatch.Stop();
            logger.LogError(stripeEx, "Stripe error while creating product and price after {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
            return Result.Failure<CreateProductAndPriceResponse>(StripeErrors.FailedToCreateProductAndPrice);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Unexpected error while creating product and price after {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
            return Result.Failure<CreateProductAndPriceResponse>(StripeErrors.FailedToCreateProductAndPrice);
        }
    }

    /// <summary>
    /// Updates an existing product's name and description in Stripe.
    /// </summary>
    /// <param name="request">The product identifier and updated name and description.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A result indicating whether the product update succeeded.</returns>
    public async Task<Result<Unit>> UpdateProductAsync(
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            logger.LogInformation("Updating Stripe product {ProductId}", request.ExternalProductId);
            ProductService productService = new();
            ProductUpdateOptions options = new()
            {
                Name = request.Name,
                Description = request.Description
            };

            await productService.UpdateAsync(request.ExternalProductId, options, cancellationToken: cancellationToken);
            stopwatch.Stop();
            logger.LogInformation("Updated Stripe product {ProductId} in {ElapsedMs}ms",
                request.ExternalProductId, stopwatch.ElapsedMilliseconds);
            return Result.Success(Unit.Value);
        }
        catch (StripeException stripeEx)
        {
            stopwatch.Stop();
            logger.LogError(stripeEx, "Stripe error while updating product {ProductId} after {ElapsedMs}ms",
                request.ExternalProductId, stopwatch.ElapsedMilliseconds);
            return Result.Failure<Unit>(StripeErrors.FailedToUpdateProduct);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Unexpected error while updating product {ProductId} after {ElapsedMs}ms",
                request.ExternalProductId, stopwatch.ElapsedMilliseconds);
            return Result.Failure<Unit>(StripeErrors.FailedToUpdateProduct);
        }
    }

    /// <summary>
    /// Adds a price to an existing product in the Stripe system and returns the ID of the created price.
    /// </summary>
    /// <param name="request">The details of the price to be added, including product ID, price in cents, currency, metadata, and optional recurring payment options.</param>
    /// <param name="token">A token to observe cancellation requests.</param>
    /// <returns>A result object containing the Stripe price ID if the operation is successful; otherwise, an error message or failure result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an unsupported recurring payment option is provided in the request.</exception>
    public async Task<Result<string>> AddPriceToProduct(CreatePriceRequest request, CancellationToken token)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            logger.LogInformation("Adding Stripe price {PriceInCents} {Currency} to product {ProductId}",
                request.PriceInCents, request.Currency, request.ProductID);
            PriceService priceService = new();

            PriceCreateOptions priceCreateOptions = new()
            {
                Currency = request.Currency,
                Metadata = request.Metadata,
                Active = true,
                UnitAmount = request.PriceInCents,
                Product = request.ProductID
            };

            if (request.PaymentRecurringOptions != null)
            {
                priceCreateOptions.Recurring = new PriceRecurringOptions()
                {
                    Interval = request.PaymentRecurringOptions switch
                    {
                        PaymentRecurringOptions.Monthly => "month",
                        PaymentRecurringOptions.Yearly => "year",
                        _ => throw new ArgumentOutOfRangeException()
                    }
                };
            }

            Price price = await priceService.CreateAsync(priceCreateOptions, cancellationToken: token);
            stopwatch.Stop();
            logger.LogInformation("Added Stripe price {PriceId} to product {ProductId} in {ElapsedMs}ms",
                price.Id, request.ProductID, stopwatch.ElapsedMilliseconds);
            return price.Id;
        }
        catch (ArgumentOutOfRangeException)
        {
            throw;
        }
        catch (StripeException stripeEx)
        {
            stopwatch.Stop();
            logger.LogError(stripeEx, "Stripe error while adding price to product {ProductId} after {ElapsedMs}ms",
                request.ProductID, stopwatch.ElapsedMilliseconds);
            return Result.Failure<string>(StripeErrors.FailedToCreateProductAndPrice);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Unexpected error while adding price to product {ProductId} after {ElapsedMs}ms",
                request.ProductID, stopwatch.ElapsedMilliseconds);
            return Result.Failure<string>(StripeErrors.FailedToCreateProductAndPrice);
        }
    }

    /// <summary>
    /// Deactivates the price and archives the product created by a failed catalog registration.
    /// Stripe products and prices with references cannot always be deleted, so both are deactivated instead.
    /// </summary>
    public async Task<Result<Unit>> DeleteProductAndPriceAsync(
        string productId, string priceId, CancellationToken cancellationToken)
    {
        Result<Unit> priceCompensationResult = Result.Success(Unit.Value);
        try
        {
            PriceService priceService = new();
            await priceService.UpdateAsync(priceId, new PriceUpdateOptions { Active = false },
                cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to deactivate Stripe price {PriceId}", priceId);
            priceCompensationResult = Result.Failure<Unit>(StripeErrors.FailedToCreateProductAndPrice);
        }

        Result<Unit> productCompensationResult = await DeleteProductAsync(productId, CancellationToken.None);
        if (productCompensationResult.IsFailure)
        {
            return productCompensationResult;
        }

        return priceCompensationResult;
    }

    private async Task<Result<Unit>> DeleteProductAsync(string productId, CancellationToken cancellationToken)
    {
        try
        {
            ProductService productService = new();
            await productService.UpdateAsync(productId, new ProductUpdateOptions { Active = false },
                cancellationToken: CancellationToken.None);
            return Result.Success(Unit.Value);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to archive Stripe product {ProductId}", productId);
            return Result.Failure<Unit>(StripeErrors.FailedToCreateProductAndPrice);
        }
    }

    /// <summary>
    /// Initiates a Stripe Checkout session for a subscription order and returns the result containing the session's details.
    /// </summary>
    /// <param name="orderRequest">The subscription order details, including customer information, trial period settings, payment method collection preferences, and behavior when no payment method is provided.</param>
    /// <param name="token">A token that allows the operation to be canceled.</param>
    /// <returns>A result object containing the details of the created Stripe Checkout session if the process is successful; otherwise, an error message.</returns>
    public Task<Result<CheckoutResult>> CheckoutSubscriptionAsync(StartSubscriptionOrderRequest orderRequest,
        CancellationToken token)
    {
        SessionCreateOptions options = CreateCheckoutSubscriptionOptions(orderRequest);
        return PerformCheckoutAsync(options, token);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="order"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    public Task<Result<CheckoutResult>> CheckoutProductAsync(StartOrderRequest order, CancellationToken token)
    {
        SessionCreateOptions options = CreateCheckoutProductOptions(order);
        return PerformCheckoutAsync(options, token);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="options"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    private async Task<Result<CheckoutResult>> PerformCheckoutAsync(SessionCreateOptions options,
        CancellationToken token)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            logger.LogInformation(
                "Creating Stripe checkout session in mode {Mode} for order {OrderID} and customer {CustomerID}",
                options.Mode, options.ClientReferenceId, options.Customer);
            SessionService sessionService = new();
            Session? session = await sessionService.CreateAsync(options, cancellationToken: token);
            stopwatch.Stop();

            if (session != null)
            {
                logger.LogInformation(
                    "Created Stripe checkout session {SessionId} for order {OrderID} in {ElapsedMs}ms",
                    session.Id, options.ClientReferenceId, stopwatch.ElapsedMilliseconds);
                return new CheckoutResult
                {
                    ExpiresAt = DateTime.UtcNow.AddHours(23),
                    InternalPaymentID = session.ClientReferenceId,
                    PaymentSessionID = session.Id,
                    Url = session.Url,
                };
            }

            logger.LogError(
                "Failed to create checkout session for order {OrderID} and customer {CustomerID} after {ElapsedMs}ms",
                options.ClientReferenceId, options.Customer, stopwatch.ElapsedMilliseconds);
            return Result.Failure<CheckoutResult>(StripeErrors.FailedToCreateCheckoutSession);
        }
        catch (StripeException stripeEx)
        {
            stopwatch.Stop();
            logger.LogError(stripeEx, "Stripe error while creating checkout session after {ElapsedMs}ms",
                stopwatch.ElapsedMilliseconds);
            return Result.Failure<CheckoutResult>(StripeErrors.FailedToCreateCheckoutSession);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex,
                "Unexpected error while creating checkout session for order {OrderID} and customer {CustomerID} after {ElapsedMs}ms",
                options.ClientReferenceId, options.Customer, stopwatch.ElapsedMilliseconds);
            return Result.Failure<CheckoutResult>(StripeErrors.FailedToCreateCheckoutSession);
        }
    }

    /// <summary>
    /// Creates session options for a Stripe Checkout process for a product order.
    /// </summary>
    /// <param name="order">The details of the product order, including customer information, payment methods, and callback URLs.</param>
    /// <returns>A <see cref="SessionCreateOptions"/> object populated with the details required for initiating a Stripe Checkout session.</returns>
    private static SessionCreateOptions CreateCheckoutProductOptions(StartOrderRequest order)
    {
        List<SessionLineItemOptions> sessionLineItemListOptions = order.OrderLines.Select(line =>
                new SessionLineItemOptions()
                {
                    Price = line.PriceRef,
                    Quantity = line.Quantity,
                    Metadata = line.Metadata
                })
            .ToList();

        return new SessionCreateOptions
        {
            Mode = "payment",
            Customer = order.CustomerID,
            PaymentMethodTypes = order.PaymentMethodsAccepted,
            LineItems = sessionLineItemListOptions,
            SuccessUrl = order.SuccessCallbackUrl,
            CancelUrl = order.FailureCallbackUrl,
            ClientReferenceId = order.OrderID,
            ExpiresAt = DateTime.UtcNow.AddHours(23),
            Metadata = order.Metadata
        };
    }

    /// <summary>
    /// Creates session options for a Stripe Checkout process for a subscription order.
    /// </summary>
    /// <param name="orderRequest">The details of the subscription order, including customer information, payment methods, trial settings, and callback URLs.</param>
    /// <returns>A <see cref="SessionCreateOptions"/> object populated with the necessary details for initiating a Stripe Checkout session for a subscription.</returns>
    private static SessionCreateOptions CreateCheckoutSubscriptionOptions(StartSubscriptionOrderRequest orderRequest)
    {
        SessionCreateOptions options = CreateCheckoutProductOptions(orderRequest);
        options.Mode = "subscription";
        options.PaymentMethodCollection = "always";
        options.SubscriptionData = new SessionSubscriptionDataOptions()
        {
            TrialSettings = new SessionSubscriptionDataTrialSettingsOptions()
            {
                EndBehavior = new SessionSubscriptionDataTrialSettingsEndBehaviorOptions()
                {
                    MissingPaymentMethod = "cancel"
                }
            },
            TrialPeriodDays = orderRequest.TrialPeriodDays,
        };
        return options;
    }
}
