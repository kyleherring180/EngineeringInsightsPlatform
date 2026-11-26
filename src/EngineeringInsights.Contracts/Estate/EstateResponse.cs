namespace EngineeringInsights.Contracts.Estate;

/// <summary>
/// Where the numbers came from, attached to every response.
/// </summary>
/// <remarks>
/// <see cref="IsMockData"/> is first because it is the one field a reader must not miss. A
/// demonstration that looks like production data is worse than no demonstration at all.
/// </remarks>
public sealed record ProvenanceContract(
    string DataSource,
    bool IsMockData,
    Guid CollectionRunId,
    DateTimeOffset CollectedAt,
    int RepositoriesCollected,
    int RepositoriesFailed,
    /// <summary>False when no user-to-team mapping has been imported, which leaves ownership unknown.</summary>
    bool TeamMappingAvailable,
    /// <summary>The file the mapping used by this run came from.</summary>
    string? TeamMappingSource,
    DateTimeOffset? TeamMappingImportedAt,
    int PeopleMapped,
    int ActivityWindowDays,
    int ApprovalsConsidered);

/// <summary>Counts by status. Deliberately not a score, and deliberately not per team.</summary>
public sealed record EstateSummaryContract(
    int RepositoriesTotal,
    IReadOnlyDictionary<string, int> ByMaintenanceStatus,
    IReadOnlyDictionary<string, int> ByProductionReach,
    int Unowned,
    int UndeclaredEnvironments);

public sealed record MaintenanceEvidenceContract(
    bool CollectionSucceeded,
    int WindowDays,
    int CommitsInWindow,
    int DistinctAuthorsInWindow,
    DateTimeOffset? LastCommitAt,
    int? DaysSinceLastCommit,
    bool HasAnyCommits,
    bool IsDisabledOnPlatform,
    /// <summary>The verdict in words, so the page does not have to reimplement the rules.</summary>
    string Explanation);

public sealed record TeamApprovalsContract(Guid TeamId, string TeamName, int ApprovalCount);

public sealed record OwnershipEvidenceContract(
    string Source,
    int ApprovalsConsidered,
    /// <summary>Approvers the imported mapping does not know, counted rather than dropped.</summary>
    int ApprovalsUnresolved,
    IReadOnlyList<TeamApprovalsContract> ByTeam,
    string? DeclaredBy,
    string? DeclaredReason,
    string? MappingSource,
    DateTimeOffset? MappingImportedAt,
    string Explanation);

public sealed record EnvironmentContract(int EnvironmentId, string Name, string Criticality);

public sealed record ProductionEvidenceContract(
    string Reach,
    IReadOnlyList<EnvironmentContract> Environments,
    int UndeclaredCount,
    string Explanation);

public sealed record RepositoryContract(
    Guid RepositoryId,
    string Name,
    string Project,
    string? DefaultBranch,
    string MaintenanceStatus,
    Guid? OwnerTeamId,
    string? OwnerTeamName,
    string ProductionReach,
    MaintenanceEvidenceContract Maintenance,
    OwnershipEvidenceContract Ownership,
    ProductionEvidenceContract Production);

public sealed record EstateResponse(
    ProvenanceContract Provenance,
    EstateSummaryContract Summary,
    IReadOnlyList<RepositoryContract> Repositories);

public sealed record RepositoryDetailResponse(
    ProvenanceContract Provenance,
    RepositoryContract Repository,
    IReadOnlyList<OwnershipOverrideContract> Overrides,
    IReadOnlyList<RepositoryHistoryContract> History);

/// <summary>One repository as a past run saw it.</summary>
public sealed record RepositoryHistoryContract(
    Guid CollectionRunId,
    DateTimeOffset ObservedAt,
    string MaintenanceStatus,
    string? OwnerTeamName,
    string ProductionReach);

public sealed record OwnershipOverrideContract(
    Guid TeamId,
    string TeamName,
    string DeclaredBy,
    string Reason,
    DateTimeOffset DeclaredAt);
