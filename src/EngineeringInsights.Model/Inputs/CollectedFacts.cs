namespace EngineeringInsights.Model.Inputs;

/// <summary>A commit, reduced to what the rules actually need.</summary>
public sealed record CollectedCommit(string Sha, string AuthorEmail, DateTimeOffset AuthoredAt);

/// <summary>An approval on a completed pull request.</summary>
public sealed record CollectedApproval(
    int PullRequestId,
    string ApproverEmail,
    string ApproverName,
    DateTimeOffset ApprovedAt);

/// <summary>An environment a pipeline for this repository deploys to.</summary>
public sealed record CollectedEnvironment(int Id, string Name);

/// <summary>
/// Everything collected for one repository in one sweep.
/// </summary>
/// <remarks>
/// <see cref="CollectionSucceeded"/> is the important field. When a repository's detail cannot be
/// fetched, we still record the repository with this set to false, so it reports Unknown rather
/// than vanishing from the inventory or — far worse — reading as Dormant because its commit list
/// happens to be empty.
/// </remarks>
public sealed record CollectedRepository(
    Guid RepositoryId,
    string Name,
    string Project,
    string? DefaultBranch,
    bool IsDisabled,
    bool CollectionSucceeded,
    IReadOnlyList<CollectedCommit> Commits,
    IReadOnlyList<CollectedApproval> Approvals,
    IReadOnlyList<CollectedEnvironment> Environments)
{
    public static CollectedRepository Failed(
        Guid repositoryId, string name, string project) =>
        new(repositoryId, name, project, DefaultBranch: null, IsDisabled: false,
            CollectionSucceeded: false, Commits: [], Approvals: [], Environments: []);
}
