using EngineeringInsights.Application.Identity;
using EngineeringInsights.Model.Identity;

namespace EngineeringInsights.Application.Interfaces.Services;

/// <summary>
/// Reads the imported mapping. Imports nothing.
/// </summary>
/// <remarks>
/// This is what replaced the Entra ID client, and the replacement is the point: the rules consume
/// a <see cref="TeamDirectory"/> either way, so changing where team membership comes from touched
/// the composition and nothing that reasons.
/// </remarks>
public interface ITeamMappingDirectory
{
    /// <summary>The mapping the rules resolve approvers against, with the import it came from.</summary>
    Task<TeamDirectory> GetDirectoryAsync(CancellationToken cancellationToken = default);

    Task<TeamMappingSummary> GetSummaryAsync(CancellationToken cancellationToken = default);

    Task<bool> IsEmptyAsync(CancellationToken cancellationToken = default);
}
