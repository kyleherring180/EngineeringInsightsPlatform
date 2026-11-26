using System.Globalization;

namespace EngineeringInsights.Model.Identity;

/// <summary>One row of an imported mapping, with the line it came from.</summary>
public sealed record TeamMappingRow(string Email, string DisplayName, string TeamName, int Line);

/// <summary>What a file turned into: the rows, or the reasons it cannot be used.</summary>
/// <remarks>
/// Both are returned rather than throwing on the first problem. Somebody fixing an export wants
/// the list of what is wrong with it, not one error at a time.
/// </remarks>
public sealed record TeamMappingParseResult(
    IReadOnlyList<TeamMappingRow> Rows, IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Reads a user-to-team CSV.
/// </summary>
/// <remarks>
/// <para>
/// Hand-rolled rather than a CSV package, because the format this accepts is deliberately small:
/// a header, three columns, optional quoting. A dependency would buy dialect handling nobody here
/// needs and would hide the one decision worth seeing, which is what counts as a bad file.
/// </para>
/// <para>
/// A value spanning several lines is not supported and is reported as an unterminated quote. The
/// alternative — guessing where the row ends — risks importing a person under the wrong team,
/// which is precisely the mistake this platform exists to stop making.
/// </para>
/// </remarks>
public static class TeamMappingCsv
{
    private static readonly string[] EmailHeaders = ["email", "mail", "upn", "userprincipalname", "user_principal_name"];
    private static readonly string[] NameHeaders = ["name", "display_name", "displayname", "full_name", "fullname"];
    private static readonly string[] TeamHeaders = ["team", "team_name", "teamname"];

    public static TeamMappingParseResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new TeamMappingParseResult([], ["The file is empty."]);
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var errors = new List<string>();
        var rows = new List<TeamMappingRow>();

        // email -> (team, line) for the first time we saw them, so a conflict can name both lines.
        var seen = new Dictionary<string, (string Team, int Line)>(StringComparer.OrdinalIgnoreCase);

        var headerLine = Array.FindIndex(lines, IsContent);

        if (headerLine < 0)
        {
            return new TeamMappingParseResult([], ["The file is empty."]);
        }

        if (!TrySplit(lines[headerLine], out var headers, out _))
        {
            return new TeamMappingParseResult([], ["The header row has an unterminated quoted value."]);
        }

        var email = IndexOf(headers, EmailHeaders);
        var team = IndexOf(headers, TeamHeaders);
        var name = IndexOf(headers, NameHeaders);

        if (email < 0 || team < 0)
        {
            return new TeamMappingParseResult([], [
                "The header must name an email column and a team column. Expected something like "
                + "'email,name,team'; found '" + string.Join(",", headers) + "'."]);
        }

        for (var index = headerLine + 1; index < lines.Length; index++)
        {
            var number = index + 1;
            var line = lines[index];

            if (!IsContent(line))
            {
                continue;
            }

            if (!TrySplit(line, out var values, out _))
            {
                errors.Add(Line(number, "unterminated quoted value."));
                continue;
            }

            var needed = Math.Max(email, team) + 1;

            if (values.Count < needed)
            {
                errors.Add(Line(number,
                    $"expected at least {needed.ToString(CultureInfo.InvariantCulture)} value(s), "
                    + $"found {values.Count.ToString(CultureInfo.InvariantCulture)}."));
                continue;
            }

            var personEmail = values[email];
            var teamName = values[team];

            if (string.IsNullOrWhiteSpace(personEmail))
            {
                errors.Add(Line(number, "the email is blank."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(teamName))
            {
                errors.Add(Line(number, $"'{personEmail}' has no team."));
                continue;
            }

            if (seen.TryGetValue(personEmail, out var first))
            {
                // One person under two teams is rejected rather than resolved. People do split
                // across teams, but which one owns a repository is a modelling decision that has
                // not been made here, and taking the last row would hide the question entirely.
                if (!string.Equals(first.Team, teamName, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(
                        $"'{personEmail}' appears under both '{first.Team}' (line "
                        + $"{first.Line.ToString(CultureInfo.InvariantCulture)}) and '{teamName}' "
                        + $"(line {number.ToString(CultureInfo.InvariantCulture)}).");
                }

                continue;
            }

            seen[personEmail] = (teamName, number);

            rows.Add(new TeamMappingRow(
                personEmail,
                name >= 0 && name < values.Count && !string.IsNullOrWhiteSpace(values[name])
                    ? values[name]
                    : personEmail,
                teamName,
                number));
        }

        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add("The file has a header but no rows.");
        }

        return new TeamMappingParseResult(rows, errors);
    }

    private static string Line(int number, string problem) =>
        $"Line {number.ToString(CultureInfo.InvariantCulture)}: {problem}";

    /// <summary>Blank lines and <c>#</c> comments are skipped, so a file can explain itself.</summary>
    private static bool IsContent(string line) =>
        !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#');

    private static int IndexOf(IReadOnlyList<string> headers, string[] candidates)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            var header = headers[index].Trim().ToLowerInvariant();

            if (Array.Exists(candidates, candidate => candidate == header))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool TrySplit(string line, out List<string> values, out string? error)
    {
        values = [];
        error = null;

        var value = new System.Text.StringBuilder();
        var quoted = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];

            if (quoted)
            {
                if (character != '"')
                {
                    value.Append(character);
                }
                else if (index + 1 < line.Length && line[index + 1] == '"')
                {
                    // "" inside a quoted value is a literal quote.
                    value.Append('"');
                    index++;
                }
                else
                {
                    quoted = false;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;

                case ',':
                    values.Add(value.ToString().Trim());
                    value.Clear();
                    break;

                default:
                    value.Append(character);
                    break;
            }
        }

        if (quoted)
        {
            error = "unterminated quoted value";
            return false;
        }

        values.Add(value.ToString().Trim());
        return true;
    }
}
