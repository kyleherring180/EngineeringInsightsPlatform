using EngineeringInsights.Application.Collection;
using EngineeringInsights.Application.Identity;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Application.Ownership;
using EngineeringInsights.Application.Queries;
using EngineeringInsights.Model.Rules;
using Microsoft.Extensions.DependencyInjection;

namespace EngineeringInsights.Application;

/// <summary>
/// Registers what this project implements.
/// </summary>
/// <remarks>
/// Each project says how its own types are wired, so the host composes four lines rather than
/// twenty registrations — and adding a service here cannot be forgotten in a host somewhere else.
/// Note what is <em>not</em> here: nothing decides whether to run against mocks, and nothing
/// reads configuration. Those are the host's decisions, and burying them in an extension method
/// is how a composition root stops being readable.
/// </remarks>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services, CollectionOptions collection, InsightsRules rules)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Both are settled configuration by the time they arrive, and the same instance serves
        // every scope: the rules a verdict was reached under must not change mid-sweep.
        services.AddSingleton(collection);
        services.AddSingleton(rules);

        services.AddScoped<ICollectionService, CollectionService>();
        services.AddScoped<IEstateQueryService, EstateQueryService>();
        services.AddScoped<IOwnershipOverrideService, OwnershipOverrideService>();
        services.AddScoped<ITeamMappingDirectory, TeamMappingDirectory>();
        services.AddScoped<ITeamMappingImporter, TeamMappingImporter>();

        return services;
    }
}
