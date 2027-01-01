using System.Globalization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Application.Behaviors;
using FinPulse.Application.Features.Auth;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Application.Features.Forecasting;
using FinPulse.Application.Features.FxPositions;
using FinPulse.Application.Messaging;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinPulse.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher>();

        // Every handler in this assembly is registered automatically, so a new use case needs no edit here.
        var handlers =
            from type in typeof(DependencyInjection).Assembly.GetTypes()
            where type is { IsClass: true, IsAbstract: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
            select (contract, type);

        foreach (var (contract, type) in handlers)
            services.AddScoped(contract, type);

        // Silent default; a host with a real transport (the Api) replaces it.
        services.TryAddSingleton<IRealtimeNotifier, NoRealtimeNotifier>();

        // Scoped like the DbContext it writes to.
        services.AddScoped<SessionIssuer>();
        services.AddScoped<ExchangeRateLookup>();
        services.AddScoped<CurrentExchangeRates>();
        services.AddScoped<FxPositionReader>();
        services.AddScoped<CashFlowSeriesReader>();

        // Validators are internal like handlers, so scanning must include internal types.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Scoped, includeInternalTypes: true);

        // Fixed to Turkish so messages do not change with the server's OS language (e.g. English in Docker).
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("tr");

        // Registration order = execution order (first is outermost). Logging wraps validation so rejections are logged too.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        return services;
    }
}
