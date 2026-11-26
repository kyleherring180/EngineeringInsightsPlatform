namespace EngineeringInsights.Model.Environments;

/// <summary>What a deployment target is, as far as we can tell from its name.</summary>
public enum EnvironmentCriticality
{
    /// <summary>Nobody has named it in a way we recognise. Reported, not guessed at.</summary>
    Undeclared = 0,
    NonProduction = 1,
    Production = 2
}

/// <summary>Whether a repository reaches production.</summary>
public enum ProductionReach
{
    /// <summary>
    /// No pipeline environment was found for this repository.
    /// </summary>
    /// <remarks>
    /// Not the same as "does not reach production". A repository released by hand, by a cron job or
    /// by something outside Azure DevOps leaves no environment for us to read, and treating that
    /// silence as a negative would hide exactly the repositories worth finding.
    /// </remarks>
    NoEnvironmentFound = 0,
    DoesNotReachProduction = 1,
    ReachesProduction = 2,
    Unknown = 3
}

/// <summary>One environment and what we concluded about it.</summary>
public sealed record EnvironmentFinding(int EnvironmentId, string Name, EnvironmentCriticality Criticality);

/// <summary>The environments behind a production-reach verdict.</summary>
public sealed record ProductionEvidence(
    ProductionReach Reach,
    IReadOnlyList<EnvironmentFinding> Environments)
{
    /// <summary>
    /// Environments nobody has named either way.
    /// </summary>
    /// <remarks>
    /// Surfaced deliberately. An environment nobody has declared is usually a sign that something
    /// is deploying somewhere nobody is tracking, which is worth knowing on its own.
    /// </remarks>
    public int UndeclaredCount =>
        Environments.Count(environment => environment.Criticality == EnvironmentCriticality.Undeclared);

    public static ProductionEvidence Unknown { get; } = new(ProductionReach.Unknown, []);
}
