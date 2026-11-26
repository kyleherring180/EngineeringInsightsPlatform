namespace EngineeringInsights.Model.Repositories;

/// <summary>
/// The measurements behind a maintenance status.
/// </summary>
/// <remarks>
/// Published alongside every verdict, because "Dormant" on its own is an accusation and "Dormant,
/// no commits in 90 days, last one 412 days ago" is something a team can check and argue with.
/// There is deliberately no score here: a number invites somebody to average it per team.
/// </remarks>
public sealed record MaintenanceEvidence(
    bool CollectionSucceeded,
    int WindowDays,
    int CommitsInWindow,
    int DistinctAuthorsInWindow,
    DateTimeOffset? LastCommitAt,
    int? DaysSinceLastCommit,
    bool HasAnyCommits,
    bool IsDisabledOnPlatform)
{
    public static MaintenanceEvidence NotCollected(int windowDays) =>
        new(CollectionSucceeded: false, windowDays, 0, 0, null, null, false, false);
}
