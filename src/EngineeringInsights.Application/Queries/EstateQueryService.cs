using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Repositories;

namespace EngineeringInsights.Application.Queries;

/// <summary>One run and the snapshots it produced.</summary>
/// <remarks>
/// The run carries which user-to-team mapping it was judged against, so a filtered view reports
/// the same provenance as an unfiltered one.
/// </remarks>
public sealed record EstateView(CollectionRun Run, IReadOnlyList<RepositorySnapshot> Repositories);

/// <inheritdoc cref="IEstateQueryService"/>
public sealed class EstateQueryService(
    ICollectionRunRepository runs, IRepositorySnapshotRepository snapshots) : IEstateQueryService
{
    /// <summary>
    /// The most recent completed run.
    /// </summary>
    /// <remarks>
    /// Completed, specifically. Serving a run that is still in progress would show a half-collected
    /// estate, which reads as an estate full of dormant repositories — the most misleading thing
    /// this platform could possibly display.
    /// </remarks>
    public Task<CollectionRun?> GetCurrentRunAsync(CancellationToken cancellationToken = default) =>
        runs.GetCurrentAsync(cancellationToken);

    public async Task<EstateView?> GetEstateAsync(
        MaintenanceStatus? status = null,
        Guid? ownerTeamId = null,
        bool? unownedOnly = null,
        CancellationToken cancellationToken = default)
    {
        var run = await runs.GetCurrentAsync(cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return null;
        }

        var repositories = await snapshots
            .GetForRunAsync(run.Id, status, ownerTeamId, unownedOnly is true, cancellationToken)
            .ConfigureAwait(false);

        return new EstateView(run, repositories);
    }

    public async Task<(CollectionRun Run, RepositorySnapshot Snapshot)?> GetRepositoryAsync(
        Guid repositoryId, CancellationToken cancellationToken = default)
    {
        var run = await runs.GetCurrentAsync(cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return null;
        }

        var snapshot = await snapshots
            .GetAsync(run.Id, repositoryId, cancellationToken)
            .ConfigureAwait(false);

        return snapshot is null ? null : (run, snapshot);
    }

    /// <summary>
    /// Every run, newest first — the audit trail behind any verdict somebody screenshotted.
    /// </summary>
    public Task<IReadOnlyList<CollectionRun>> GetRunsAsync(
        int limit = 20, CancellationToken cancellationToken = default) =>
        runs.GetRecentAsync(limit, cancellationToken);

    /// <summary>
    /// The history of one repository across runs.
    /// </summary>
    /// <remarks>
    /// This is what snapshots buy. Without them there is no way to tell whether a rule change
    /// improved the answers or merely changed them.
    /// </remarks>
    public Task<IReadOnlyList<RepositorySnapshot>> GetHistoryAsync(
        Guid repositoryId, int limit = 30, CancellationToken cancellationToken = default) =>
        snapshots.GetHistoryAsync(repositoryId, limit, cancellationToken);
}
