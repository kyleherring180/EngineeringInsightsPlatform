using EngineeringInsights.Model.Inputs;

namespace EngineeringInsights.Application.Interfaces.Proxy;

/// <summary>A repository as the platform lists it, before any rule has looked at it.</summary>
public sealed record PlatformRepository(Guid Id, string Name, string? DefaultBranch, bool IsDisabled);

/// <summary>How a deployment ended, in our vocabulary rather than a platform's.</summary>
/// <remarks>
/// <see cref="Unrecorded"/> is not the same as a failure. Azure DevOps leaves the result empty on
/// some records, and treating that as "did not deploy" would quietly shrink the set of
/// repositories we believe reach production — the opposite of the error worth making.
/// </remarks>
public enum DeploymentOutcome
{
    Unrecorded = 0,
    Succeeded = 1,
    Failed = 2
}

/// <summary>A deployment, reduced to the pipeline that ran it and how it ended.</summary>
/// <remarks>
/// The pipeline is the link back to a repository: a deployment record names the pipeline, and a
/// pipeline belongs to the repository holding its definition.
/// </remarks>
public sealed record PlatformDeployment(int PipelineId, DeploymentOutcome Outcome);

/// <summary>
/// The Azure DevOps surface this MVP needs, and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// A port: declared here, implemented in the Proxy project. It is stated in the application's own
/// types — a commit, an approval, an environment — so nothing above this line knows what Azure
/// DevOps calls things, how it pages, or that it speaks JSON at all. Translating the platform's
/// shapes is the adapter's job.
/// </para>
/// <para>
/// The name keeps the vendor in it on purpose. The concepts here — projects, pipelines,
/// environments — are Azure DevOps concepts, and pretending otherwise behind a hopeful
/// <c>ICodePlatformClient</c> would promise a GitHub adapter that could not honestly implement
/// it. A second platform gets a second port and the rules stay where they are.
/// </para>
/// <para>
/// Every method throws <see cref="PlatformUnavailableException"/> when the platform cannot be
/// reached, and that is the only failure a caller is expected to handle.
/// </para>
/// </remarks>
public interface IAzureDevOpsClient
{
    /// <summary>The projects in the organisation, by name.</summary>
    Task<IReadOnlyList<string>> GetProjectsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PlatformRepository>> GetRepositoriesAsync(
        string project, CancellationToken cancellationToken);

    Task<IReadOnlyList<CollectedCommit>> GetCommitsAsync(
        string project, Guid repositoryId, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Approvals on completed pull requests. A rejection is not an approval.</summary>
    Task<IReadOnlyList<CollectedApproval>> GetApprovalsAsync(
        string project, Guid repositoryId, CancellationToken cancellationToken);

    /// <summary>The pipelines defined in a repository, by id.</summary>
    Task<IReadOnlyList<int>> GetPipelineIdsAsync(
        string project, Guid repositoryId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CollectedEnvironment>> GetEnvironmentsAsync(
        string project, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlatformDeployment>> GetDeploymentsAsync(
        string project, int environmentId, CancellationToken cancellationToken);
}
