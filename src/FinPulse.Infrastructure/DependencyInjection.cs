using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.Infrastructure;

public static class DependencyInjection
{
    // Takes the connection string, not IConfiguration, so Infrastructure does not care where it is stored.
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // Same scoped instance as AppDbContext, so changes made through the interface are saved together.
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Stateless and thread-safe, so one instance serves every request.
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();

        return services;
    }
}
