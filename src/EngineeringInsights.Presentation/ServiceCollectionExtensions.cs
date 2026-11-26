using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace EngineeringInsights.Presentation;

/// <summary>
/// Registers the published API surface.
/// </summary>
/// <remarks>
/// The controllers live in this project rather than the host, so how they are configured lives
/// here too — otherwise the JSON settings the contracts depend on would be a convention kept in
/// somebody else's file.
/// </remarks>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services
            .AddControllers()
            .AddJsonOptions(options =>
                // Statuses are published as names rather than numbers: a consumer reading
                // "Dormant" cannot misinterpret it, and a consumer reading 1 eventually will.
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails();

        return services;
    }
}
