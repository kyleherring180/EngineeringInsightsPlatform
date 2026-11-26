using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Model.Repositories;

namespace EngineeringInsights.Model.Rules;

/// <summary>Commit cadence in, maintenance status out. Pure and deterministic.</summary>
public static class MaintenanceEvaluator
{
    public static (MaintenanceStatus Status, MaintenanceEvidence Evidence) Evaluate(
        CollectedRepository repository,
        InsightsRules rules,
        DateTimeOffset asOf)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(rules);

        // Absence of data is not evidence of dormancy. If collection failed for this repository,
        // defaulting it to Dormant would tell a team their critical service is abandoned because
        // something timed out on our side.
        if (!repository.CollectionSucceeded)
        {
            return (MaintenanceStatus.Unknown, MaintenanceEvidence.NotCollected(rules.ActivityWindowDays));
        }

        var since = asOf.AddDays(-rules.ActivityWindowDays);
        var inWindow = repository.Commits.Where(commit => commit.AuthoredAt >= since).ToList();
        var lastCommit = repository.Commits.Count > 0
            ? repository.Commits.Max(commit => commit.AuthoredAt)
            : (DateTimeOffset?)null;

        var evidence = new MaintenanceEvidence(
            CollectionSucceeded: true,
            WindowDays: rules.ActivityWindowDays,
            CommitsInWindow: inWindow.Count,
            DistinctAuthorsInWindow: inWindow
                .Select(commit => commit.AuthorEmail)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count(),
            LastCommitAt: lastCommit,
            DaysSinceLastCommit: lastCommit is { } last ? (int)(asOf - last).TotalDays : null,
            HasAnyCommits: repository.Commits.Count > 0,
            IsDisabledOnPlatform: repository.IsDisabled);

        // A repository with no commits at all has never been used. Calling that Dormant implies it
        // was once active and has been let go, which is a different and wrong story.
        if (!evidence.HasAnyCommits)
        {
            return (MaintenanceStatus.Unknown, evidence);
        }

        return (inWindow.Count >= rules.MinimumCommitsInWindow
            ? MaintenanceStatus.Active
            : MaintenanceStatus.Dormant, evidence);
    }
}
