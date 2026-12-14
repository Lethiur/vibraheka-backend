using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Application.Common.Behaviours;
using VibraHeka.Application.Users.Commands.RegisterUser;
using VibraHeka.Domain.Catalog.Ports.In;

namespace VibraHeka.Application;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
        => builder.Services.AddApplicationServices();

    private static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(RequestLoggingBehaviour<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AdminAuthorizationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehaviour<,>));


        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.LicenseKey =
                "eyJhbGciOiJSUzI1NiIsImtpZCI6Ikx1Y2t5UGVubnlTb2Z0d2FyZUxpY2Vuc2VLZXkvYmJiMTNhY2I1OTkwNGQ4OWI0Y2IxYzg1ZjA4OGNjZjkiLCJ0eXAiOiJKV1QifQ.eyJpc3MiOiJodHRwczovL2x1Y2t5cGVubnlzb2Z0d2FyZS5jb20iLCJhdWQiOiJMdWNreVBlbm55U29mdHdhcmUiLCJleHAiOiIxNzk2MTY5NjAwIiwiaWF0IjoiMTc2NDcxNjYwMiIsImFjY291bnRfaWQiOiIwMTlhZTE0ZGZjZTY3OGY1OTQ1Y2UyYTk5NWIzYTQxYSIsImN1c3RvbWVyX2lkIjoiY3RtXzAxa2JnbXdydnJhMXMzbjFyZnI3em5tNGY2Iiwic3ViX2lkIjoiLSIsImVkaXRpb24iOiIwIiwidHlwZSI6IjIifQ.JK9w_CcUISE2heXbzk2SPQpPjxMQu7EvsoqRIUp312k5jurNm8h1iFlQSiOkq7k3f2A1DKkWrISL72perZPcQa7lnBVO2T7EwVlAJnc7LHLQ5lpE5u7RiTunyblRGirZY6X0EKZ_hbW77dmtxP4kyKgUdKyXtVAvZYWjimJKF130RxxUhqYp5lG6maFNJd0IxqA92AJ1Yf7eVzpJiO2DeY1338jGvfiuBrXZhWkszR2PSPukttnNQ0Z1l9YT03l94XuXcyZRHQfnU4RpDrMYlfpVXKpSWLenXW0r3SPR0ag3ptJjAmTsbz2BbqFlL5KyNVgGBqFU786ivhZRt1BqyA";
        });

        services.AddValidatorsFromAssemblyContaining<RegisterUserCommand>();
        services.AddTransient<ISellableItemPriceService, SellableItemPriceService>();
        services.AddSingleton<RegisterSellableProductUseCase>();
        services.AddSingleton<IRegisterSellableProductUseCase>(sp =>
            sp.GetRequiredService<RegisterSellableProductUseCase>());
        services.AddSingleton<IRegisterSellableItemPort>(sp =>
            sp.GetRequiredService<RegisterSellableProductUseCase>());
        services.AddSingleton<ICatalogProductUpdateDispatcher, SynchronousStripeProductUpdateDispatcher>();
        services.AddSingleton<ISyncCatalogProductUpdateUseCase, SyncCatalogProductUpdateUseCase>();
        services.AddSingleton<IBundleComponentValidationService, BundleComponentValidationService>();
        return services;
    }
}
