using EngineeringInsights.Application.Identity;

namespace EngineeringInsights.Application.Interfaces.Services;

/// <summary>
/// Imports a user-to-team CSV, all or nothing.
/// </summary>
/// <remarks>
/// Two callers: the upload endpoint, and the seeder that imports the bundled file on first run.
/// Both go through here rather than writing rows directly, so the demo exercises the same
/// parsing, validation and upsert that an upload does.
/// </remarks>
public interface ITeamMappingImporter
{
    Task<TeamMappingImportResult> ImportAsync(
        string? csv, string source, CancellationToken cancellationToken = default);
}
