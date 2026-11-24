using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;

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

        // Pipeline behaviors are registered explicitly (tasks 27, 29) because their order matters.
        return services;
    }
}
