using EngineeringInsights.Model.Identity;

namespace EngineeringInsights.Application.Interfaces.Repositories;

/// <summary>One team in the stored mapping, and how many people it holds.</summary>
public sealed record MappedTeamSummary(Guid TeamId, string TeamName, int PeopleCount);

/// <summary>
/// Stores the imported user-to-team mapping.
/// </summary>
/// <remarks>
/// <see cref="ApplyAsync"/> takes an already validated set of assignments and writes them in one
/// operation: teams created where they are new, people updated where they are known, and the
/// import recorded. The split is deliberate — deciding what a file means is the application's job
/// and belongs where it can be tested without a database, while doing it atomically is the
/// adapter's.
/// </remarks>
public interface ITeamMappingRepository
{
    Task ApplyAsync(
        TeamMappingImport import,
        IReadOnlyList<TeamAssignment> assignments,
        CancellationToken cancellationToken = default);

    /// <summary>Everybody in the mapping, with the team they belong to.</summary>
    Task<IReadOnlyList<TeamMember>> GetMembersAsync(CancellationToken cancellationToken = default);

    /// <summary>The import in force, which is what an answer cites.</summary>
    Task<TeamMappingImport?> GetLatestImportAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MappedTeamSummary>> GetTeamsAsync(CancellationToken cancellationToken = default);

    /// <summary>False before anything has been imported, which is what the seeder checks.</summary>
    Task<bool> HasAnyPeopleAsync(CancellationToken cancellationToken = default);
}
