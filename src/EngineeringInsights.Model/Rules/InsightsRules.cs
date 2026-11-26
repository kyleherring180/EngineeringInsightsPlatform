namespace EngineeringInsights.Model.Rules;

/// <summary>
/// Every threshold in the platform, in one place.
/// </summary>
/// <remarks>
/// These are the numbers I would be asked to defend, so they live together rather than being
/// scattered through the code that uses them. They are configuration, not constants, which is what
/// makes them cheap to change once they have been calibrated against a real estate.
/// </remarks>
public sealed record InsightsRules
{
    public static readonly InsightsRules Default = new();

    /// <summary>The window used to decide Active against Dormant.</summary>
    public int ActivityWindowDays { get; init; } = 90;

    /// <summary>Commits needed inside the window to count as Active.</summary>
    public int MinimumCommitsInWindow { get; init; } = 1;

    /// <summary>
    /// How many recent approvals ownership is inferred from, regardless of age.
    /// </summary>
    /// <remarks>
    /// Deliberately not a time window, and deliberately not the same rule as the one above. If
    /// ownership were also scoped to 90 days, then every dormant repository would have no approvals
    /// in range and so no owner — and the tool would fail on exactly the repositories it is most
    /// useful for. Ownership is a slow-moving fact; dormancy is a question about a window.
    /// </remarks>
    public int ApprovalsConsidered { get; init; } = 20;

    /// <summary>Environment name fragments that mean production.</summary>
    public IReadOnlyList<string> ProductionNameFragments { get; init; } = ["prod"];

    /// <summary>
    /// Environment name fragments that mean explicitly not production.
    /// </summary>
    /// <remarks>
    /// The pre-production entries are here because of a test I expected to pass and did not:
    /// "pre-prod" contains "prod", so without them a staging environment is reported as
    /// production. Checking this list first is only half the defence — the list also has to
    /// actually contain the names people use.
    /// </remarks>
    public IReadOnlyList<string> NonProductionNameFragments { get; init; } =
        ["dev", "test", "qa", "staging", "sandbox", "uat", "accept", "preprod", "pre-prod", "pre-production"];
}
