using System.Text;
using EngineeringInsights.Application.Interfaces.Proxy;
using EngineeringInsights.Proxy.AzureDevOps;
using EngineeringInsights.Proxy.Mock;
using Microsoft.Extensions.DependencyInjection;

namespace EngineeringInsights.Proxy;

/// <summary>
/// Registers the Azure DevOps adapter behind its port.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Wires the platform client, optionally over the mock transport.
    /// </summary>
    /// <remarks>
    /// <paramref name="useMocks"/> swaps the primary message handler and nothing else, so URL
    /// building, deserialisation and paging are the same code in both modes. It is a parameter
    /// rather than something read from configuration here: whether this is a demonstration is the
    /// host's decision to make and to display, not a detail for an adapter to discover.
    /// </remarks>
    public static IServiceCollection AddAzureDevOps(
        this IServiceCollection services, AzureDevOpsOptions options, bool useMocks)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(options with
        {
            // The fixture's organisation, so the mock runs with nothing configured at all.
            Organization = useMocks && options.Organization.Length == 0
                ? "example-bank"
                : options.Organization
        });

        var platform = services.AddHttpClient<IAzureDevOpsClient, AzureDevOpsClient>(client =>
        {
            client.BaseAddress = new Uri("https://dev.azure.com/", UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(100);

            if (!string.IsNullOrWhiteSpace(options.PersonalAccessToken))
            {
                // Azure DevOps takes a PAT as basic auth with an empty username.
                client.DefaultRequestHeaders.Authorization = new("Basic",
                    Convert.ToBase64String(
                        Encoding.ASCII.GetBytes($":{options.PersonalAccessToken}")));
            }
        });

        if (useMocks)
        {
            platform.ConfigurePrimaryHttpMessageHandler(() => new MockAzureDevOpsHandler());
        }

        return services;
    }
}
