using System.Net;
using EngineeringInsights.Application.Interfaces.Proxy;
using EngineeringInsights.Proxy.AzureDevOps;
using EngineeringInsights.Proxy.Mock;
using EngineeringInsights.Tests.Support;

namespace EngineeringInsights.Tests.Proxy;

/// <summary>
/// The adapter's two jobs: speak HTTP, and let nothing about HTTP escape.
/// </summary>
public sealed class AzureDevOpsClientTests
{
    /// <remarks>
    /// The application contains a platform outage without knowing the platform speaks HTTP. If
    /// this leaked <c>HttpRequestException</c> instead, the layer that is meant to be free of
    /// transport detail would be catching one — and would silently stop catching anything the day
    /// an adapter talked to something else.
    /// </remarks>
    [Fact]
    public async Task A_platform_that_cannot_be_reached_is_reported_as_the_ports_own_failure()
    {
        using var transport = Transport(new UnreachableHandler());
        var client = Client(transport);

        var error = await Assert.ThrowsAsync<PlatformUnavailableException>(
            () => client.GetProjectsAsync(CancellationToken.None));

        Assert.IsType<HttpRequestException>(error.InnerException);
    }

    [Fact]
    public async Task A_platform_that_answers_with_a_failure_is_the_same_failure()
    {
        using var transport = Transport(new StatusHandler(HttpStatusCode.InternalServerError));
        var client = Client(transport);

        await Assert.ThrowsAsync<PlatformUnavailableException>(
            () => client.GetRepositoriesAsync("Payments", CancellationToken.None));
    }

    /// <remarks>
    /// Shutting down is not an outage. Recording it as one would mark repositories Unknown every
    /// time the host was redeployed mid-sweep.
    /// </remarks>
    [Fact]
    public async Task A_cancellation_the_caller_asked_for_is_not_an_outage()
    {
        using var transport = Transport(new MockAzureDevOpsHandler());
        var client = Client(transport);
        using var cancelled = new CancellationTokenSource();

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetProjectsAsync(cancelled.Token));
    }

    /// <remarks>
    /// The mapping moved into the adapter with the DTOs, so this is where it is covered: what
    /// comes back is already the application's own types, with the platform's vote thresholds and
    /// result strings resolved on this side of the port.
    /// </remarks>
    [Fact]
    public async Task What_comes_back_is_stated_in_the_applications_own_types()
    {
        using var transport = Transport(new MockAzureDevOpsHandler());
        var client = Client(transport);

        var projects = await client.GetProjectsAsync(CancellationToken.None);
        Assert.Contains("Payments", projects, StringComparer.Ordinal);

        var repositories = await client.GetRepositoriesAsync("Payments", CancellationToken.None);
        var repository = Assert.Single(repositories, candidate => candidate.Name == "payments-api");

        var approvals = await client.GetApprovalsAsync(
            "Payments", repository.Id, CancellationToken.None);

        Assert.NotEmpty(approvals);
        Assert.All(approvals, approval =>
            Assert.Contains("@example-bank.test", approval.ApproverEmail, StringComparison.Ordinal));

        var environments = await client.GetEnvironmentsAsync("Payments", CancellationToken.None);

        // Two repositories in this project deploy to an environment called "prod", so the name is
        // not unique — which is itself why the join runs on the environment's id.
        var production = environments.First(environment => environment.Name == "prod");

        var deployments = await client.GetDeploymentsAsync(
            "Payments", production.Id, CancellationToken.None);

        Assert.NotEmpty(deployments);
        Assert.All(deployments, deployment =>
            Assert.Equal(DeploymentOutcome.Succeeded, deployment.Outcome));
    }

    private static HttpClient Transport(HttpMessageHandler handler) =>
        new(handler) { BaseAddress = new Uri("https://dev.azure.com/") };

    private static AzureDevOpsClient Client(HttpClient transport) =>
        new(transport, new AzureDevOpsOptions { Organization = "example-bank" });
}
