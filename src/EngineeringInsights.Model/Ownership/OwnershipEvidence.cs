namespace EngineeringInsights.Model.Ownership;

/// <summary>How an owner was arrived at.</summary>
public enum OwnerSource
{
    /// <summary>Nobody could be identified.</summary>
    None = 0,

    /// <summary>Inferred from the team of the most frequent approvers.</summary>
    InferredFromApprovals = 1,

    /// <summary>Somebody told us, which overrides the inference.</summary>
    Declared = 2,

    /// <summary>No user-to-team mapping has been imported, so no inference was possible.</summary>
    MappingUnavailable = 3
}

/// <summary>Approvals attributed to one team.</summary>
public sealed record TeamApprovals(Guid TeamId, string TeamName, int ApprovalCount);

/// <summary>
/// The claims behind an owner.
/// </summary>
/// <remarks>
/// <para>
/// The full distribution is published rather than only the winner. If approvals are genuinely split
/// between two teams, the reader can see that for themselves and use the override — which a single
/// "owner: Payments" line would have hidden completely.
/// </para>
/// <para>
/// The mapping this was resolved against is named here as well. An inferred owner rests on a file
/// somebody uploaded, and a team can only argue with an answer when they can see what produced it:
/// "Payments Platform, from the mapping imported on 20 November" is checkable in a way that
/// "Payments Platform" is not.
/// </para>
/// </remarks>
public sealed record OwnershipEvidence(
    OwnerSource Source,
    int ApprovalsConsidered,
    int ApprovalsUnresolved,
    IReadOnlyList<TeamApprovals> ByTeam,
    string? DeclaredBy,
    string? DeclaredReason,
    /// <summary>The file the user-to-team mapping came from, when one was used.</summary>
    string? MappingSource = null,
    DateTimeOffset? MappingImportedAt = null)
{
    public static OwnershipEvidence None(OwnerSource source) =>
        new(source, 0, 0, [], null, null);
}
