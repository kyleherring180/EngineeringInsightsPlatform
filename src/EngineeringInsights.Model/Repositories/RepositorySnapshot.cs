using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Identity;
using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Rules;

namespace EngineeringInsights.Model.Repositories;

/// <summary>
/// What one repository looked like in one sweep: the verdicts and the evidence behind them.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot per run, rather than one mutable row per repository. Repository data changes
/// constantly, and without history there is no way to tell whether a rule change improved the
/// answers or just changed them. It also means any verdict on screen can be traced back to the run
/// that produced it.
/// </para>
/// <para>
/// The evidence is stored with the verdict rather than being recomputed on read, so what the API
/// serves is the answer that was actually given at the time.
/// </para>
/// </remarks>
public sealed class RepositorySnapshot
{
    private RepositorySnapshot() { }

    private RepositorySnapshot(
        Guid collectionRunId,
        Guid repositoryId,
        string name,
        string project,
        string? defaultBranch,
        DateTimeOffset observedAt,
        MaintenanceStatus maintenanceStatus,
        MaintenanceEvidence maintenanceEvidence,
        Guid? ownerTeamId,
        string? ownerTeamName,
        OwnershipEvidence ownershipEvidence,
        ProductionEvidence productionEvidence)
    {
        CollectionRunId = collectionRunId;
        RepositoryId = repositoryId;
        Name = name;
        Project = project;
        DefaultBranch = defaultBranch;
        ObservedAt = observedAt;
        MaintenanceStatus = maintenanceStatus;
        MaintenanceEvidence = maintenanceEvidence;
        OwnerTeamId = ownerTeamId;
        OwnerTeamName = ownerTeamName;
        OwnershipEvidence = ownershipEvidence;
        ProductionEvidence = productionEvidence;
    }

    public Guid CollectionRunId { get; private set; }

    public Guid RepositoryId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Project { get; private set; } = string.Empty;

    public string? DefaultBranch { get; private set; }

    public DateTimeOffset ObservedAt { get; private set; }

    public MaintenanceStatus MaintenanceStatus { get; private set; }

    public MaintenanceEvidence MaintenanceEvidence { get; private set; } = null!;

    public Guid? OwnerTeamId { get; private set; }

    public string? OwnerTeamName { get; private set; }

    public OwnershipEvidence OwnershipEvidence { get; private set; } = null!;

    public ProductionEvidence ProductionEvidence { get; private set; } = null!;

    /// <summary>
    /// Applies all three rules to one collected repository.
    /// </summary>
    /// <remarks>
    /// The single place the rules meet. Keeping it here rather than in the collection service means
    /// the reasoning can be tested without a database, an HTTP client or a sweep.
    /// </remarks>
    public static RepositorySnapshot Create(
        Guid collectionRunId,
        CollectedRepository repository,
        TeamDirectory directory,
        OwnershipOverride? declared,
        InsightsRules rules,
        DateTimeOffset asOf)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var (status, maintenance) = MaintenanceEvaluator.Evaluate(repository, rules, asOf);
        var (teamId, teamName, ownership) = OwnershipResolver.Resolve(repository, directory, declared, rules);
        var production = EnvironmentClassifier.Evaluate(repository, rules);

        return new RepositorySnapshot(
            collectionRunId,
            repository.RepositoryId,
            repository.Name,
            repository.Project,
            repository.DefaultBranch,
            asOf,
            status,
            maintenance,
            teamId,
            teamName,
            ownership,
            production);
    }
}
