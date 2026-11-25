using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinPulse.Infrastructure;

public static class DependencyInjection
{
    // Takes values, not IConfiguration, so Infrastructure does not care where they are stored.
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions)
    {
        jwtOptions.Validate();

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // Same scoped instance as AppDbContext, so changes made through the interface are saved together.
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Handlers ask TimeProvider for "now" instead of DateTime.UtcNow, so tests can freeze the clock.
        services.TryAddSingleton(TimeProvider.System);

        // Stateless and thread-safe, so one instance serves every request.
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton(jwtOptions);
        services.AddSingleton<ITokenProvider, JwtTokenProvider>();

        return services;
    }
}
