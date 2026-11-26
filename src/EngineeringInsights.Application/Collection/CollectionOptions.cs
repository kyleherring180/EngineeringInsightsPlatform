using EngineeringInsights.Model.Collection;

namespace EngineeringInsights.Application.Collection;

public sealed record CollectionOptions
{
    public DataSource DataSource { get; init; } = DataSource.Mock;

    /// <summary>How often the scheduled sweep runs.</summary>
    /// <remarks>
    /// Daily is ample. Ownership and maintenance status move over weeks, not minutes, so polling
    /// harder would spend API quota to learn nothing — and it is quota that would be needed for
    /// the first real estate of a few thousand repositories.
    /// </remarks>
    public TimeSpan SweepInterval { get; init; } = TimeSpan.FromDays(1);

    public bool SweepOnStartupWhenEmpty { get; init; } = true;
}

public sealed record CollectionResult(
    Guid CollectionRunId,
    int ProjectsSwept,
    int RepositoriesCollected,
    int RepositoriesFailed,
    int PeopleMapped,
    bool TeamMappingAvailable);
