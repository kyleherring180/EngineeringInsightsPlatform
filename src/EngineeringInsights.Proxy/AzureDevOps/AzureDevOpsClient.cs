using System.Globalization;
using System.Net.Http.Json;
using EngineeringInsights.Application.Interfaces.Proxy;
using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Proxy.AzureDevOps.Dtos;

namespace EngineeringInsights.Proxy.AzureDevOps;

/// <summary>
/// A thin client over the Azure DevOps REST API.
/// </summary>
/// <remarks>
/// <para>
/// Paging is followed through the <c>x-ms-continuationtoken</c> response header, which is where
/// Azure DevOps puts it rather than in the body. That detail is the reason the mock substitutes at
/// the HTTP layer: a stub of <see cref="IAzureDevOpsClient"/> would never have exercised it, and
/// paging is exactly the kind of thing that works in a demo and fails on the first real
/// organisation with more than one page of repositories.
/// </para>
/// <para>
/// Everything that leaves this class is a port type. The JSON shapes, the vote threshold that
/// counts as an approval, the result string that counts as a successful deployment — all of it
/// stops here.
/// </para>
/// </remarks>
public sealed class AzureDevOpsClient(HttpClient client, AzureDevOpsOptions options) : IAzureDevOpsClient
{
    private const string ContinuationHeader = "x-ms-continuationtoken";
    private const int MaxPages = 500;

    public async Task<IReadOnlyList<string>> GetProjectsAsync(CancellationToken cancellationToken) =>
        (await GetAllAsync<ProjectDto>($"{options.Organization}/_apis/projects", cancellationToken)
            .ConfigureAwait(false))
        .ToProjectNames();

    public async Task<IReadOnlyList<PlatformRepository>> GetRepositoriesAsync(
        string project, CancellationToken cancellationToken) =>
        (await GetAllAsync<RepositoryDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/git/repositories",
                cancellationToken)
            .ConfigureAwait(false))
        .ToRepositories();

    public async Task<IReadOnlyList<CollectedCommit>> GetCommitsAsync(
        string project, Guid repositoryId, DateTimeOffset since, CancellationToken cancellationToken) =>
        (await GetAllAsync<CommitDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/git/repositories/{repositoryId}/commits"
                + $"?searchCriteria.fromDate={Uri.EscapeDataString(since.UtcDateTime.ToString("O", CultureInfo.InvariantCulture))}",
                cancellationToken)
            .ConfigureAwait(false))
        .ToCommits();

    public async Task<IReadOnlyList<CollectedApproval>> GetApprovalsAsync(
        string project, Guid repositoryId, CancellationToken cancellationToken) =>
        (await GetAllAsync<PullRequestDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/git/repositories/{repositoryId}/pullrequests"
                + $"?searchCriteria.status=completed&$top={options.PullRequestSampleSize}",
                cancellationToken)
            .ConfigureAwait(false))
        .ToApprovals();

    public async Task<IReadOnlyList<int>> GetPipelineIdsAsync(
        string project, Guid repositoryId, CancellationToken cancellationToken) =>
        (await GetAllAsync<BuildDefinitionDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/build/definitions"
                + $"?repositoryId={repositoryId}&repositoryType=TfsGit",
                cancellationToken)
            .ConfigureAwait(false))
        .ToPipelineIds();

    public async Task<IReadOnlyList<CollectedEnvironment>> GetEnvironmentsAsync(
        string project, CancellationToken cancellationToken) =>
        (await GetAllAsync<EnvironmentDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/distributedtask/environments",
                cancellationToken)
            .ConfigureAwait(false))
        .ToEnvironments();

    public async Task<IReadOnlyList<PlatformDeployment>> GetDeploymentsAsync(
        string project, int environmentId, CancellationToken cancellationToken) =>
        (await GetAllAsync<DeploymentRecordDto>(
                $"{options.Organization}/{Uri.EscapeDataString(project)}/_apis/distributedtask/environments/"
                + $"{environmentId}/environmentdeploymentrecords",
                cancellationToken)
            .ConfigureAwait(false))
        .ToDeployments();

    /// <summary>
    /// Every page of a list endpoint, with transport failures restated as the port's own.
    /// </summary>
    /// <remarks>
    /// A caller is told the platform could not be reached, not that an HTTP request failed. The
    /// wrapping is here rather than above because here is the only place that knows this is HTTP
    /// at all. A cancellation the caller asked for is rethrown untouched: shutting down is not an
    /// outage, and recording it as one would mark repositories Unknown on every deploy.
    /// </remarks>
    private async Task<IReadOnlyList<T>> GetAllAsync<T>(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await GetAllPagesAsync<T>(path, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException error)
        {
            throw new PlatformUnavailableException(
                $"Azure DevOps did not answer for '{path}'.", error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PlatformUnavailableException(
                $"Azure DevOps timed out for '{path}'.", error);
        }
    }

    private async Task<IReadOnlyList<T>> GetAllPagesAsync<T>(
        string path, CancellationToken cancellationToken)
    {
        var all = new List<T>();
        string? continuation = null;
        var pages = 0;

        do
        {
            var separator = path.Contains('?', StringComparison.Ordinal) ? "&" : "?";
            var url = $"{path}{separator}api-version={options.ApiVersion}";

            if (continuation is not null)
            {
                url += $"&continuationToken={Uri.EscapeDataString(continuation)}";
            }

            using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var page = await response.Content
                .ReadFromJsonAsync<ApiCollection<T>>(cancellationToken)
                .ConfigureAwait(false);

            if (page is not null)
            {
                all.AddRange(page.Value);
            }

            continuation = response.Headers.TryGetValues(ContinuationHeader, out var values)
                ? values.FirstOrDefault()
                : null;

            // A guard rather than a limit anyone should hit. A server that keeps returning a token
            // would otherwise loop forever, and an infinite loop inside a nightly job is the kind
            // of bug that is only noticed by the API quota running out.
            pages++;
        }
        while (!string.IsNullOrEmpty(continuation) && pages < MaxPages);

        return all;
    }
}
