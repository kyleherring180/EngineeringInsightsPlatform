namespace EngineeringInsights.Contracts.Runs;

public sealed record RunContract(
    Guid Id,
    string DataSource,
    bool IsMockData,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int RepositoriesCollected,
    int RepositoriesFailed);

public sealed record SweepResponse(
    RunContract Run,
    int ProjectsSwept,
    int PeopleMapped,
    bool TeamMappingAvailable);
