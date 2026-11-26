using System.Security.Cryptography;
using System.Text;

namespace EngineeringInsights.Model.Identity;

/// <summary>A team, as named by an imported mapping.</summary>
public sealed class MappedTeam
{
    private MappedTeam() { }

    public MappedTeam(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Id = TeamIdentity.ForName(Name);
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;
}

/// <summary>One person and the team they were last imported under.</summary>
/// <remarks>
/// Keyed by email because that is the value the CSV and an Azure DevOps approval record agree on.
/// It is the join that makes the whole ownership inference possible, and the place it is most
/// likely to break: a person whose approvals carry a different address than the export is simply
/// unmapped.
/// </remarks>
public sealed class MappedPerson
{
    private MappedPerson() { }

    public MappedPerson(string email, string displayName, Guid teamId, Guid importId, DateTimeOffset updatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        Email = email.Trim();
        DisplayName = displayName?.Trim() is { Length: > 0 } name ? name : Email;
        TeamId = teamId;
        ImportId = importId;
        UpdatedAt = updatedAt;
    }

    public string Email { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public Guid TeamId { get; private set; }

    /// <summary>The import this row last came from.</summary>
    public Guid ImportId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public void UpdateFrom(string displayName, Guid teamId, Guid importId, DateTimeOffset updatedAt)
    {
        DisplayName = displayName?.Trim() is { Length: > 0 } name ? name : Email;
        TeamId = teamId;
        ImportId = importId;
        UpdatedAt = updatedAt;
    }
}

/// <summary>One accepted CSV import.</summary>
/// <remarks>
/// Recorded even though the people rows carry the same information, because a snapshot has to be
/// able to cite the mapping it was evaluated against. Without a row per import, ownership from an
/// old run cannot be reproduced once somebody changes team.
/// </remarks>
public sealed class TeamMappingImport
{
    private TeamMappingImport() { }

    public TeamMappingImport(string source, DateTimeOffset importedAt, int peopleImported, int teamsImported)
    {
        Id = Guid.CreateVersion7();
        Source = string.IsNullOrWhiteSpace(source) ? "(unnamed file)" : source.Trim();
        ImportedAt = importedAt;
        PeopleImported = peopleImported;
        TeamsImported = teamsImported;
    }

    public Guid Id { get; private set; }

    /// <summary>Where the rows came from: an uploaded file name, or the bundled seed file.</summary>
    public string Source { get; private set; } = string.Empty;

    public DateTimeOffset ImportedAt { get; private set; }

    public int PeopleImported { get; private set; }

    public int TeamsImported { get; private set; }
}

/// <summary>One validated row: a person and the team they are being assigned to.</summary>
/// <remarks>
/// What the application hands the repository once a file has been read and checked. The team's
/// name travels with its id so the adapter can create a team it has not seen before without
/// deriving anything itself.
/// </remarks>
public sealed record TeamAssignment(string Email, string DisplayName, Guid TeamId, string TeamName);

/// <summary>
/// Team identifiers derived from the team name.
/// </summary>
/// <remarks>
/// A CSV carries no identifiers, and inventing one per import would mean the same team got a new
/// id every time somebody uploaded a file — which would silently orphan every ownership override
/// ever recorded. Deriving the id from the name keeps it stable across imports and machines. The
/// trade-off is that renaming a team reads as a new team, which is the right failure: a rename is
/// something a human should confirm rather than something an importer should assume.
/// </remarks>
public static class TeamIdentity
{
    public static Guid ForName(string name)
    {
        var normalised = (name ?? string.Empty).Trim().ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalised));

        Span<byte> bytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(bytes);

        // Version 8 (custom) and the RFC 9562 variant, so this is a well-formed UUID rather than
        // sixteen arbitrary bytes wearing a Guid.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes);
    }
}
