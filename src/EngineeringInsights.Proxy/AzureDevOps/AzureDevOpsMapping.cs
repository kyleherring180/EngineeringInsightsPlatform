using EngineeringInsights.Application.Interfaces.Proxy;
using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Proxy.AzureDevOps.Dtos;

namespace EngineeringInsights.Proxy.AzureDevOps;

/// <summary>
/// Azure DevOps shapes to the types the port promises.
/// </summary>
/// <remarks>
/// The translation lives in the adapter, which is what keeps the platform's vocabulary out of
/// everything above it. Adding GitHub later means another adapter doing this job, not a change to
/// anything that reasons.
/// </remarks>
internal static class AzureDevOpsMapping
{
    internal static IReadOnlyList<string> ToProjectNames(this IEnumerable<ProjectDto> projects) =>
        [.. projects
            .Where(project => !string.IsNullOrWhiteSpace(project.Name))
            .Select(project => project.Name!)];

    internal static IReadOnlyList<PlatformRepository> ToRepositories(
        this IEnumerable<RepositoryDto> repositories) =>
        [.. repositories.Select(repository => new PlatformRepository(
            repository.Id,
            repository.Name ?? "(unnamed)",
            repository.DefaultBranch,
            repository.IsDisabled))];

    internal static IReadOnlyList<CollectedCommit> ToCommits(this IEnumerable<CommitDto> commits) =>
        [.. commits
            .Where(commit => commit.Author?.Date is not null
                && !string.IsNullOrWhiteSpace(commit.Author.Email)
                && !string.IsNullOrWhiteSpace(commit.CommitId))
            // The same commit appears twice when it is reachable from more than one branch.
            .GroupBy(commit => commit.CommitId!, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Select(commit => new CollectedCommit(
                commit.CommitId!,
                commit.Author!.Email!,
                commit.Author.Date!.Value))];

    /// <summary>
    /// Approvals from completed pull requests.
    /// </summary>
    /// <remarks>
    /// A vote of 10 is "approved" and 5 is "approved with suggestions". Anything lower is not an
    /// approval and must not be counted as one — the whole assumption is that approving is an act
    /// of authority, which a rejection plainly is not. That the threshold is 5 is an Azure DevOps
    /// fact, so it is applied here rather than somewhere that would have to learn it.
    /// </remarks>
    internal static IReadOnlyList<CollectedApproval> ToApprovals(
        this IEnumerable<PullRequestDto> pullRequests) =>
        [.. pullRequests
            .Where(pullRequest => pullRequest.ClosedDate is not null)
            .SelectMany(pullRequest => (pullRequest.Reviewers ?? [])
                .Where(reviewer => reviewer.Vote >= 5)
                .Where(reviewer => !string.IsNullOrWhiteSpace(reviewer.UniqueName))
                .Select(reviewer => new CollectedApproval(
                    pullRequest.PullRequestId,
                    reviewer.UniqueName!,
                    reviewer.DisplayName ?? reviewer.UniqueName!,
                    pullRequest.ClosedDate!.Value)))];

    internal static IReadOnlyList<int> ToPipelineIds(this IEnumerable<BuildDefinitionDto> pipelines) =>
        [.. pipelines.Select(pipeline => pipeline.Id).Distinct()];

    internal static IReadOnlyList<CollectedEnvironment> ToEnvironments(
        this IEnumerable<EnvironmentDto> environments) =>
        [.. environments
            .Where(environment => !string.IsNullOrWhiteSpace(environment.Name))
            .Select(environment => new CollectedEnvironment(environment.Id, environment.Name!))];

    /// <summary>
    /// Deployment records, with the platform's result string read into an outcome.
    /// </summary>
    /// <remarks>
    /// An empty result becomes <see cref="DeploymentOutcome.Unrecorded"/> rather than a failure.
    /// Whether an unrecorded deployment still counts as reaching production is a judgement, and
    /// it belongs to the application — this only reports what the platform said.
    /// </remarks>
    internal static IReadOnlyList<PlatformDeployment> ToDeployments(
        this IEnumerable<DeploymentRecordDto> deployments) =>
        [.. deployments.Select(deployment => new PlatformDeployment(
            deployment.DefinitionId,
            deployment.Result switch
            {
                null or "" => DeploymentOutcome.Unrecorded,
                "succeeded" => DeploymentOutcome.Succeeded,
                _ => DeploymentOutcome.Failed
            }))];
}
