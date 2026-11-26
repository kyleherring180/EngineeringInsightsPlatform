using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EngineeringInsights.Data;

/// <summary>
/// Registers the storage adapters behind the repository ports.
/// </summary>
/// <remarks>
/// That SQLite is the store is decided here rather than in the host, because it is a storage
/// decision and nothing above this project is allowed to know it. Moving to Postgres is this file
/// and a provider package.
/// </remarks>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddStorage(
        this IServiceCollection services, string? connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDbContext<InsightsDbContext>(options => options.UseSqlite(connectionString));

        services.AddScoped<ICollectionRunRepository, CollectionRunRepository>();
        services.AddScoped<IRepositorySnapshotRepository, RepositorySnapshotRepository>();
        services.AddScoped<IOwnershipOverrideRepository, OwnershipOverrideRepository>();
        services.AddScoped<ITeamMappingRepository, TeamMappingRepository>();

        return services;
    }
}

/// <summary>Bringing the schema up to date at startup.</summary>
public static class ServiceProviderExtensions
{
    /// <summary>
    /// Applies any outstanding migrations.
    /// </summary>
    /// <remarks>
    /// On startup because the MVP is meant to clone and run with no setup step. On a real
    /// deployment this belongs in a release step instead — migrating from every instance of a
    /// scaled-out web app is a race nobody needs.
    /// </remarks>
    public static async Task MigrateStorageAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();

        var database = scope.ServiceProvider.GetRequiredService<InsightsDbContext>();

        await database.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }
}
