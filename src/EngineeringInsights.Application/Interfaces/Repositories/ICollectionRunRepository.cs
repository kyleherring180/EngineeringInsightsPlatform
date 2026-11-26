using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Repositories;

namespace EngineeringInsights.Application.Interfaces.Repositories;

/// <summary>
/// Stores sweeps and the snapshots they produced.
/// </summary>
/// <remarks>
/// <para>
/// A run and its snapshots are written together by <see cref="CompleteAsync"/> rather than row by
/// row, because a half-written run is the one thing the read side must never see: a partially
/// collected estate reads as an estate full of dormant repositories.
/// </para>
/// <para>
/// That also keeps saving out of the application entirely. There is no unit of work to pass
/// around and no <c>SaveChangesAsync</c> above this line — the repository is handed whole
/// operations, not a transaction to manage.
/// </para>
/// </remarks>
public interface ICollectionRunRepository
{
    /// <summary>Records that a sweep has begun. An incomplete run is never served as current.</summary>
    Task StartAsync(CollectionRun run, CancellationToken cancellationToken = default);

    /// <summary>Stores the finished run together with every snapshot it produced.</summary>
    Task CompleteAsync(
        CollectionRun run,
        IReadOnlyList<RepositorySnapshot> snapshots,
        CancellationToken cancellationToken = default);

    /// <summary>The most recent completed run, or null when nothing has been collected yet.</summary>
    Task<CollectionRun?> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs newest first — the audit trail behind any verdict somebody screenshotted.</summary>
    Task<IReadOnlyList<CollectionRun>> GetRecentAsync(int limit, CancellationToken cancellationToken = default);
}
