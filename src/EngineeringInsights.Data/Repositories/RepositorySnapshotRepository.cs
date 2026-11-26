using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Model.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Data.Repositories;

/// <inheritdoc cref="IRepositorySnapshotRepository"/>
public sealed class RepositorySnapshotRepository(InsightsDbContext database)
    : IRepositorySnapshotRepository
{
    public async Task<IReadOnlyList<RepositorySnapshot>> GetForRunAsync(
        Guid collectionRunId,
        MaintenanceStatus? status = null,
        Guid? ownerTeamId = null,
        bool unownedOnly = false,
        CancellationToken cancellationToken = default)
    {
        var query = database.RepositorySnapshots
            .AsNoTracking()
            .Where(snapshot => snapshot.CollectionRunId == collectionRunId);

        if (status is { } wanted)
        {
            query = query.Where(snapshot => snapshot.MaintenanceStatus == wanted);
        }

        if (ownerTeamId is { } team)
        {
            query = query.Where(snapshot => snapshot.OwnerTeamId == team);
        }

        if (unownedOnly)
        {
            query = query.Where(snapshot => snapshot.OwnerTeamId == null);
        }

        return await query
            // Grouped and ordered by name, never ranked. A default sort by "days dormant"
            // descending is a league table however it is labelled.
            .OrderBy(snapshot => snapshot.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<RepositorySnapshot?> GetAsync(
        Guid collectionRunId, Guid repositoryId, CancellationToken cancellationToken = default) =>
        database.RepositorySnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(
                snapshot => snapshot.CollectionRunId == collectionRunId
                    && snapshot.RepositoryId == repositoryId,
                cancellationToken);

    public async Task<IReadOnlyList<RepositorySnapshot>> GetHistoryAsync(
        Guid repositoryId, int limit, CancellationToken cancellationToken = default) =>
        await database.RepositorySnapshots
            .AsNoTracking()
            .Where(snapshot => snapshot.RepositoryId == repositoryId)
            .OrderByDescending(snapshot => snapshot.ObservedAt)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<bool> HasBeenSeenAsync(Guid repositoryId, CancellationToken cancellationToken = default) =>
        database.RepositorySnapshots
            .AsNoTracking()
            .AnyAsync(snapshot => snapshot.RepositoryId == repositoryId, cancellationToken);
}
