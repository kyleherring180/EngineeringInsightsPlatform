using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Data.Repositories;

/// <inheritdoc cref="ICollectionRunRepository"/>
public sealed class CollectionRunRepository(InsightsDbContext database) : ICollectionRunRepository
{
    public async Task StartAsync(CollectionRun run, CancellationToken cancellationToken = default)
    {
        database.CollectionRuns.Add(run);

        // Saved before the sweep begins so that a run which then crashes leaves a record of
        // having been attempted. It has no CompletedAt, so no reader will ever serve it.
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CompleteAsync(
        CollectionRun run,
        IReadOnlyList<RepositorySnapshot> snapshots,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshots);

        database.RepositorySnapshots.AddRange(snapshots);
        database.CollectionRuns.Update(run);

        // One SaveChanges, so one transaction: the snapshots and the completion that publishes
        // them land together or not at all.
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<CollectionRun?> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        database.CollectionRuns
            .AsNoTracking()
            .Where(run => run.CompletedAt != null)
            .OrderByDescending(run => run.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CollectionRun>> GetRecentAsync(
        int limit, CancellationToken cancellationToken = default) =>
        await database.CollectionRuns
            .AsNoTracking()
            .OrderByDescending(run => run.StartedAt)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
