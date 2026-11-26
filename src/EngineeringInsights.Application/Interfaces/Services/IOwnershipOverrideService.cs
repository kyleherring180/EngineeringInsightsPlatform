using EngineeringInsights.Model.Ownership;

namespace EngineeringInsights.Application.Interfaces.Services;

/// <summary>
/// Records a human correction to an inferred owner, which outranks anything we infer.
/// </summary>
/// <remarks>
/// Plain values rather than a request contract, because the application does not reference the
/// published API shapes — a contract should not become a constraint on internal refactoring.
/// Presentation does that mapping.
/// </remarks>
public interface IOwnershipOverrideService
{
    /// <summary>Returns null when the repository has never been collected.</summary>
    Task<OwnershipOverride?> DeclareAsync(
        Guid repositoryId,
        Guid teamId,
        string teamName,
        string declaredBy,
        string reason,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OwnershipOverride>> GetAsync(
        Guid repositoryId, CancellationToken cancellationToken = default);
}
