using EngineeringInsights.Model.Ownership;

namespace EngineeringInsights.Application.Interfaces.Repositories;

/// <summary>
/// Stores human corrections to an inferred owner.
/// </summary>
/// <remarks>
/// Corrections accumulate rather than being overwritten, and nothing here collapses them to a
/// winner. Deciding that the most recent correction per repository applies is a rule, so it stays
/// in the application where it can be read, not in a query where it would be invisible.
/// </remarks>
public interface IOwnershipOverrideRepository
{
    Task AddAsync(OwnershipOverride declared, CancellationToken cancellationToken = default);

    /// <summary>Every correction for one repository, newest first.</summary>
    Task<IReadOnlyList<OwnershipOverride>> GetForRepositoryAsync(
        Guid repositoryId, CancellationToken cancellationToken = default);

    /// <summary>Every correction, for a sweep to apply across the estate.</summary>
    Task<IReadOnlyList<OwnershipOverride>> GetAllAsync(CancellationToken cancellationToken = default);
}
