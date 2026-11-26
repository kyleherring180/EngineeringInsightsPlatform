using System.Globalization;
using EngineeringInsights.Application.Queries;
using EngineeringInsights.Contracts.Estate;
using EngineeringInsights.Contracts.Runs;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Repositories;
using EngineeringInsights.Model.Rules;

namespace EngineeringInsights.Presentation.Mapping;

/// <summary>
/// Domain to contracts.
/// </summary>
/// <remarks>
/// <para>
/// Application returns domain types and this is the only place they become the published shapes.
/// That keeps the API free to change independently of the model, and it keeps the model free of
/// serialisation concerns.
/// </para>
/// <para>
/// The explanation strings are built here on purpose. If the dashboard had to turn evidence into a
/// sentence itself, it would be reimplementing the rules in JavaScript and the two would drift —
/// and the first sign of that would be a page confidently explaining a verdict it had got wrong.
/// </para>
/// </remarks>
public static class ContractMapping
{
    public static ProvenanceContract ToProvenance(this CollectionRun run, InsightsRules rules)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(rules);

        return new ProvenanceContract(
            DataSource: run.DataSource.ToString(),
            IsMockData: run.DataSource == DataSource.Mock,
            CollectionRunId: run.Id,
            CollectedAt: run.StartedAt,
            RepositoriesCollected: run.RepositoriesCollected,
            RepositoriesFailed: run.RepositoriesFailed,
            TeamMappingAvailable: run.PeopleMapped > 0,
            TeamMappingSource: run.TeamMappingSource,
            TeamMappingImportedAt: run.TeamMappingImportedAt,
            PeopleMapped: run.PeopleMapped,
            ActivityWindowDays: rules.ActivityWindowDays,
            ApprovalsConsidered: rules.ApprovalsConsidered);
    }

    public static RepositoryContract ToContract(this RepositorySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return new RepositoryContract(
            snapshot.RepositoryId,
            snapshot.Name,
            snapshot.Project,
            snapshot.DefaultBranch,
            snapshot.MaintenanceStatus.ToString(),
            snapshot.OwnerTeamId,
            snapshot.OwnerTeamName,
            snapshot.ProductionEvidence.Reach.ToString(),
            snapshot.MaintenanceEvidence.ToContract(snapshot.MaintenanceStatus),
            snapshot.OwnershipEvidence.ToContract(snapshot.OwnerTeamName),
            snapshot.ProductionEvidence.ToContract());
    }

    public static EstateResponse ToContract(this EstateView estate, InsightsRules rules)
    {
        ArgumentNullException.ThrowIfNull(estate);

        var repositories = estate.Repositories.Select(ToContract).ToList();

        var summary = new EstateSummaryContract(
            RepositoriesTotal: repositories.Count,
            ByMaintenanceStatus: repositories
                .GroupBy(repository => repository.MaintenanceStatus)
                .ToDictionary(group => group.Key, group => group.Count()),
            ByProductionReach: repositories
                .GroupBy(repository => repository.ProductionReach)
                .ToDictionary(group => group.Key, group => group.Count()),
            Unowned: repositories.Count(repository => repository.OwnerTeamId is null),
            UndeclaredEnvironments: repositories.Sum(repository => repository.Production.UndeclaredCount));

        return new EstateResponse(estate.Run.ToProvenance(rules), summary, repositories);
    }

    public static RunContract ToContract(this CollectionRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        return new RunContract(
            run.Id,
            run.DataSource.ToString(),
            run.DataSource == DataSource.Mock,
            run.StartedAt,
            run.CompletedAt,
            run.RepositoriesCollected,
            run.RepositoriesFailed);
    }

    public static OwnershipOverrideContract ToContract(this OwnershipOverride declared)
    {
        ArgumentNullException.ThrowIfNull(declared);

        return new OwnershipOverrideContract(
            declared.TeamId, declared.TeamName, declared.DeclaredBy, declared.Reason, declared.DeclaredAt);
    }

    public static RepositoryHistoryContract ToHistoryContract(this RepositorySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return new RepositoryHistoryContract(
            snapshot.CollectionRunId,
            snapshot.ObservedAt,
            snapshot.MaintenanceStatus.ToString(),
            snapshot.OwnerTeamName,
            snapshot.ProductionEvidence.Reach.ToString());
    }

    private static MaintenanceEvidenceContract ToContract(
        this MaintenanceEvidence evidence, MaintenanceStatus status) =>
        new(evidence.CollectionSucceeded,
            evidence.WindowDays,
            evidence.CommitsInWindow,
            evidence.DistinctAuthorsInWindow,
            evidence.LastCommitAt,
            evidence.DaysSinceLastCommit,
            evidence.HasAnyCommits,
            evidence.IsDisabledOnPlatform,
            Explain(evidence, status));

    private static string Explain(MaintenanceEvidence evidence, MaintenanceStatus status)
    {
        if (!evidence.CollectionSucceeded)
        {
            return "We could not read this repository's history in this run, so no verdict is "
                + "claimed. Absence of data is not evidence of dormancy.";
        }

        if (!evidence.HasAnyCommits)
        {
            return "This repository has never been committed to, so it is not dormant — dormant "
                + "would imply it was once active and has been let go.";
        }

        var last = evidence.DaysSinceLastCommit is { } days
            ? $"the last commit was {days.ToString(CultureInfo.InvariantCulture)} days ago"
            : "no commit date is recorded";

        var disabled = evidence.IsDisabledOnPlatform
            ? " Azure DevOps also reports it as disabled."
            : string.Empty;

        return status == MaintenanceStatus.Active
            ? $"{evidence.CommitsInWindow} commit(s) by {evidence.DistinctAuthorsInWindow} author(s) "
              + $"in the last {evidence.WindowDays} days; {last}.{disabled}"
            : $"No commits in the last {evidence.WindowDays} days; {last}.{disabled}";
    }

    private static OwnershipEvidenceContract ToContract(
        this OwnershipEvidence evidence, string? ownerTeamName) =>
        new(evidence.Source.ToString(),
            evidence.ApprovalsConsidered,
            evidence.ApprovalsUnresolved,
            [.. evidence.ByTeam.Select(team =>
                new TeamApprovalsContract(team.TeamId, team.TeamName, team.ApprovalCount))],
            evidence.DeclaredBy,
            evidence.DeclaredReason,
            evidence.MappingSource,
            evidence.MappingImportedAt,
            Explain(evidence, ownerTeamName));

    private static string Explain(OwnershipEvidence evidence, string? ownerTeamName) =>
        evidence.Source switch
        {
            OwnerSource.Declared =>
                $"{evidence.DeclaredBy} declared {ownerTeamName} as the owner: {evidence.DeclaredReason} "
                + "A declared owner overrides anything we infer.",

            OwnerSource.MappingUnavailable =>
                "No user-to-team mapping has been imported, so approvers could not be resolved to "
                + "teams. Ownership is unknown rather than absent. Upload a CSV to resolve it.",

            OwnerSource.InferredFromApprovals =>
                $"{ownerTeamName} approved {evidence.ByTeam[0].ApprovalCount} of the last "
                + $"{evidence.ApprovalsConsidered.ToString(CultureInfo.InvariantCulture)} pull requests"
                // A tie is called a tie. Saying "ahead of Core Banking on 2" when both approved
                // twice would misrepresent the one case this distribution exists to expose, and the
                // winner there was decided only by who approved most recently.
                + (evidence.ByTeam.Count > 1
                    ? evidence.ByTeam[1].ApprovalCount == evidence.ByTeam[0].ApprovalCount
                        ? $", level with {evidence.ByTeam[1].TeamName} on "
                          + $"{evidence.ByTeam[1].ApprovalCount} — this one was decided only by who "
                          + "approved most recently, so it is worth checking."
                        : $", ahead of {evidence.ByTeam[1].TeamName} on {evidence.ByTeam[1].ApprovalCount}."
                    : ".")
                + (evidence.ApprovalsUnresolved > 0
                    ? $" {evidence.ApprovalsUnresolved} approver(s) are not in the imported mapping "
                      + "and were not attributed to any team."
                    : string.Empty)
                + Attribution(evidence),

            _ => "No completed pull request approvals were found, so there is nobody to infer an "
                + "owner from. Somebody will have to tell us."
        };

    /// <summary>
    /// Names the file behind an inferred owner.
    /// </summary>
    /// <remarks>
    /// An inferred owner rests on a mapping somebody uploaded, and a mapping is only as current as
    /// the last export. Saying which file and when lets a team judge the answer instead of taking
    /// it on trust.
    /// </remarks>
    private static string Attribution(OwnershipEvidence evidence) =>
        evidence.MappingSource is { Length: > 0 } source
            ? $" Team membership came from {source}"
              + (evidence.MappingImportedAt is { } importedAt
                  ? $", imported on {importedAt.UtcDateTime.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}."
                  : ".")
            : string.Empty;

    private static ProductionEvidenceContract ToContract(this ProductionEvidence evidence) =>
        new(evidence.Reach.ToString(),
            [.. evidence.Environments.Select(environment => new EnvironmentContract(
                environment.EnvironmentId, environment.Name, environment.Criticality.ToString()))],
            evidence.UndeclaredCount,
            Explain(evidence));

    private static string Explain(ProductionEvidence evidence) =>
        evidence.Reach switch
        {
            ProductionReach.Unknown =>
                "We could not read this repository's pipelines in this run.",

            ProductionReach.NoEnvironmentFound =>
                "No Azure DevOps pipeline environment is linked to this repository. That is not the "
                + "same as not reaching production — anything released by hand, by a cron job or "
                + "outside Azure DevOps leaves no record for us to read.",

            ProductionReach.ReachesProduction =>
                "Deploys to "
                + string.Join(", ", evidence.Environments
                    .Where(environment => environment.Criticality == EnvironmentCriticality.Production)
                    .Select(environment => environment.Name))
                + ", which we read as production."
                + (evidence.UndeclaredCount > 0
                    ? $" {evidence.UndeclaredCount} further environment(s) are not named either way."
                    : string.Empty),

            _ =>
                "Every environment we found is named as non-production: "
                + string.Join(", ", evidence.Environments.Select(environment => environment.Name))
                + "."
                + (evidence.UndeclaredCount > 0
                    ? " Some are not named either way, so this could be wrong."
                    : string.Empty)
        };
}
