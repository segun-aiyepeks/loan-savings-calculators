using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NairaPlan.Application.Abstractions;
using NairaPlan.Infrastructure.Persistence;

namespace NairaPlan.Infrastructure;

/// <summary>
/// Registers EF Core SQLite DbContext, repositories, and database seeder.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<NairaPlanDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<IScenarioRepository, EfScenarioRepository>();
        services.AddScoped<NairaPlanSeeder>();

        return services;
    }
}
