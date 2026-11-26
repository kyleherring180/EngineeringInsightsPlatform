using EngineeringInsights.Application.Collection;

namespace EngineeringInsights.Application.Interfaces.Services;

/// <summary>
/// One sweep: read the platform, apply the rules, store a snapshot per repository.
/// </summary>
/// <remarks>
/// Behind an interface because two callers drive it for different reasons — the schedule, and the
/// endpoint that sweeps on demand so a correction applies immediately — and because a collector
/// running as its own process would be a third.
/// </remarks>
public interface ICollectionService
{
    Task<CollectionResult> SweepAsync(DateTimeOffset asOf, CancellationToken cancellationToken = default);
}
