using EngineeringInsights.Application.Queries;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Repositories;

namespace EngineeringInsights.Application.Interfaces.Services;

/// <summary>
/// Reads snapshots. Evaluates nothing.
/// </summary>
/// <remarks>
/// Keeping the rules out of the read path is what makes a verdict reproducible: the API serves the
/// row that was written at the time, not a fresh calculation that might quietly disagree with what
/// somebody saw yesterday.
/// </remarks>
public interface IEstateQueryService
{
    Task<CollectionRun?> GetCurrentRunAsync(CancellationToken cancellationToken = default);

    Task<EstateView?> GetEstateAsync(
        MaintenanceStatus? status = null,
        Guid? ownerTeamId = null,
        bool? unownedOnly = null,
        CancellationToken cancellationToken = default);

    Task<(CollectionRun Run, RepositorySnapshot Snapshot)?> GetRepositoryAsync(
        Guid repositoryId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CollectionRun>> GetRunsAsync(
        int limit = 20, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RepositorySnapshot>> GetHistoryAsync(
        Guid repositoryId, int limit = 30, CancellationToken cancellationToken = default);
}
