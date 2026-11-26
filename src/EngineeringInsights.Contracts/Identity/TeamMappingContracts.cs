namespace EngineeringInsights.Contracts.Identity;

/// <summary>One team in the current mapping.</summary>
/// <remarks>
/// A count of people, deliberately not a count of repositories. Per-team repository counts are the
/// first step towards a league table, and this endpoint exists to answer "who can I assign?".
/// </remarks>
public sealed record MappedTeamContract(Guid TeamId, string TeamName, int PeopleCount);

/// <summary>The user-to-team mapping as it stands, and where it came from.</summary>
public sealed record TeamMappingContract(
    int PeopleMapped,
    string? Source,
    DateTimeOffset? ImportedAt,
    IReadOnlyList<MappedTeamContract> Teams);

/// <summary>The result of uploading a mapping file.</summary>
public sealed record TeamMappingImportResponse(
    bool Accepted,
    int PeopleImported,
    int TeamsImported,
    TeamMappingContract Mapping);
