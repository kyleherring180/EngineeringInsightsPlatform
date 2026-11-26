using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Model.Ownership;
using Microsoft.Extensions.Logging;

namespace EngineeringInsights.Application.Ownership;

/// <summary>
/// Records a human correction to an inferred owner.
/// </summary>
/// <remarks>
/// Writing a correction does not recompute anything. It applies on the next sweep, or immediately
/// via the sweep endpoint, which keeps a snapshot an honest record of what the rules said at the
/// time it was taken.
/// </remarks>
public sealed class OwnershipOverrideService(
    IOwnershipOverrideRepository overrides,
    IRepositorySnapshotRepository snapshots,
    TimeProvider clock,
    ILogger<OwnershipOverrideService> logger) : IOwnershipOverrideService
{
    public async Task<OwnershipOverride?> DeclareAsync(
        Guid repositoryId,
        Guid teamId,
        string teamName,
        string declaredBy,
        string reason,
        CancellationToken cancellationToken = default)
    {
        // Only against repositories we have actually seen, so a typo in an id is rejected rather
        // than silently stored forever against nothing.
        var known = await snapshots
            .HasBeenSeenAsync(repositoryId, cancellationToken)
            .ConfigureAwait(false);

        if (!known)
        {
            return null;
        }

        var declared = new OwnershipOverride(
            Guid.CreateVersion7(),
            repositoryId,
            teamId,
            teamName,
            declaredBy,
            reason,
            clock.GetUtcNow());

        await overrides.AddAsync(declared, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "{DeclaredBy} declared {Team} as the owner of {Repository}: {Reason}",
            declared.DeclaredBy, declared.TeamName, repositoryId, declared.Reason);

        return declared;
    }

    /// <summary>
    /// Every correction for a repository, newest first.
    /// </summary>
    /// <remarks>
    /// Kept rather than overwritten. If people keep correcting the same team in the same
    /// direction, that is the inference being wrong in a pattern rather than noise — and that
    /// signal only exists if the history is preserved.
    /// </remarks>
    public Task<IReadOnlyList<OwnershipOverride>> GetAsync(
        Guid repositoryId, CancellationToken cancellationToken = default) =>
        overrides.GetForRepositoryAsync(repositoryId, cancellationToken);
}
