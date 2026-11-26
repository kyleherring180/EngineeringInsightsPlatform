using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Model.Ownership;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Data.Repositories;

/// <inheritdoc cref="IOwnershipOverrideRepository"/>
public sealed class OwnershipOverrideRepository(InsightsDbContext database)
    : IOwnershipOverrideRepository
{
    public async Task AddAsync(OwnershipOverride declared, CancellationToken cancellationToken = default)
    {
        database.OwnershipOverrides.Add(declared);

        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<OwnershipOverride>> GetForRepositoryAsync(
        Guid repositoryId, CancellationToken cancellationToken = default) =>
        await database.OwnershipOverrides
            .AsNoTracking()
            .Where(declared => declared.RepositoryId == repositoryId)
            .OrderByDescending(declared => declared.DeclaredAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<OwnershipOverride>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        await database.OwnershipOverrides
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
