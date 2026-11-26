namespace EngineeringInsights.Model.Identity;

/// <summary>A person and the team they belong to, according to the imported mapping.</summary>
public sealed record TeamMember(string Email, string DisplayName, Guid TeamId, string TeamName);

/// <summary>Which import a mapping came from, so a verdict can be traced back to a file.</summary>
/// <remarks>
/// Carried with the directory rather than looked up later. The question a reader asks about an
/// inferred owner is "says who?", and the answer is a named file with a date on it.
/// </remarks>
public sealed record TeamMappingProvenance(string Source, DateTimeOffset ImportedAt);

/// <summary>
/// Who belongs to which team, as the last imported CSV sees it.
/// </summary>
/// <remarks>
/// <para>
/// Sourced from an imported file rather than from Entra ID, because Entra is grouped for access
/// control: it commonly stops at the domain level, while the teams this platform is about sit
/// inside a domain. Reading it would not leave gaps so much as give confident answers at the wrong
/// level.
/// </para>
/// <para>
/// The honest cost is staleness. Entra has pressure behind it — being wrong there has security
/// consequences — and a file has none: it is as current as the last time somebody exported one.
/// That is why <see cref="TeamMappingProvenance"/> travels with the mapping and ends up on screen
/// next to the owner it produced.
/// </para>
/// </remarks>
public sealed class TeamDirectory
{
    private readonly Dictionary<string, TeamMember> _byEmail;

    public TeamDirectory(IEnumerable<TeamMember> members, TeamMappingProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(members);

        _byEmail = members
            .GroupBy(member => member.Email, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        Provenance = provenance;
    }

    public static TeamDirectory Empty { get; } = new([]);

    /// <summary>Which import this mapping came from, or null when nothing has been imported.</summary>
    public TeamMappingProvenance? Provenance { get; }

    public bool IsEmpty => _byEmail.Count == 0;

    public int MemberCount => _byEmail.Count;

    /// <summary>
    /// The team an email belongs to, or null when the mapping has never heard of them.
    /// </summary>
    /// <remarks>
    /// Null is common and expected: bots, service accounts, contractors and anybody who joined
    /// since the last import approve pull requests without appearing in the file. They are counted
    /// as unmapped and published as such, rather than being guessed at or quietly dropped.
    /// </remarks>
    public TeamMember? Find(string email) =>
        _byEmail.GetValueOrDefault(email);
}
