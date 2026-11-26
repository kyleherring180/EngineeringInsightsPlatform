using EngineeringInsights.Model.Repositories;

namespace EngineeringInsights.Application.Interfaces.Repositories;

/// <summary>
/// Reads stored snapshots.
/// </summary>
/// <remarks>
/// Read-only on purpose: snapshots are written with the run that produced them, through
/// <see cref="ICollectionRunRepository.CompleteAsync"/>. Filters are explicit methods rather than
/// an <c>IQueryable</c> handed upwards, so what the database is asked for is visible here instead
/// of being assembled somewhere else and translated by surprise.
/// </remarks>
public interface IRepositorySnapshotRepository
{
    Task<IReadOnlyList<RepositorySnapshot>> GetForRunAsync(
        Guid collectionRunId,
        MaintenanceStatus? status = null,
        Guid? ownerTeamId = null,
        bool unownedOnly = false,
        CancellationToken cancellationToken = default);

    Task<RepositorySnapshot?> GetAsync(
        Guid collectionRunId, Guid repositoryId, CancellationToken cancellationToken = default);

    /// <summary>One repository across runs, newest first. This is what snapshots are for.</summary>
    Task<IReadOnlyList<RepositorySnapshot>> GetHistoryAsync(
        Guid repositoryId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Whether a repository has ever been collected, so a typo in an id can be rejected.</summary>
    Task<bool> HasBeenSeenAsync(Guid repositoryId, CancellationToken cancellationToken = default);
}
