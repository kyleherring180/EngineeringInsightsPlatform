using EngineeringInsights.Model.Identity;

namespace EngineeringInsights.Tests.Identity;

/// <summary>
/// What counts as a usable mapping file.
/// </summary>
/// <remarks>
/// These are the rules a person exporting from a directory has to satisfy, so they are worth
/// pinning precisely: everything the parser rejects is a repository that would otherwise have been
/// attributed to the wrong team.
/// </remarks>
public sealed class TeamMappingCsvTests
{
    [Fact]
    public void A_well_formed_file_parses_to_one_row_per_person()
    {
        var result = TeamMappingCsv.Parse(
            """
            email,name,team
            ana@example-bank.test,Ana Silva,Payments Platform
            ben@example-bank.test,Ben Okafor,Payments Platform
            """);

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Payments Platform", result.Rows[0].TeamName);
        Assert.Equal("Ana Silva", result.Rows[0].DisplayName);
    }

    [Fact]
    public void Blank_lines_and_comments_are_skipped_so_a_file_can_explain_itself()
    {
        var result = TeamMappingCsv.Parse(
            """
            # Exported from the HR system on 20 November.

            email,name,team

            ana@example-bank.test,Ana Silva,Payments Platform
            """);

        Assert.True(result.IsValid);
        Assert.Single(result.Rows);
    }

    [Fact]
    public void A_quoted_value_may_contain_a_comma()
    {
        var result = TeamMappingCsv.Parse(
            """
            email,name,team
            dirk@example-bank.test,"Visser, Dirk",Core Banking
            """);

        Assert.True(result.IsValid);
        Assert.Equal("Visser, Dirk", result.Rows[0].DisplayName);
    }

    [Theory]
    [InlineData("mail,team")]
    [InlineData("upn,team_name")]
    [InlineData("Email,Display_Name,Team")]
    public void The_header_names_are_forgiving_because_exports_disagree(string header)
    {
        var result = TeamMappingCsv.Parse(header + "\nana@example-bank.test,Ana,Payments Platform");

        Assert.True(result.IsValid);
    }

    /// <remarks>
    /// The decision this file exists to make. People genuinely do split across teams, but which
    /// team owns a repository is a modelling question nobody has answered here, and taking the
    /// last row would hide it behind an answer that looks confident.
    /// </remarks>
    [Fact]
    public void One_person_under_two_teams_is_rejected_and_both_lines_are_named()
    {
        var result = TeamMappingCsv.Parse(
            """
            email,name,team
            ana@example-bank.test,Ana Silva,Payments Platform
            ana@example-bank.test,Ana Silva,Core Banking
            """);

        Assert.False(result.IsValid);

        var error = Assert.Single(result.Errors);
        Assert.Contains("Payments Platform", error, StringComparison.Ordinal);
        Assert.Contains("Core Banking", error, StringComparison.Ordinal);
        Assert.Contains("line 2", error, StringComparison.Ordinal);
        Assert.Contains("line 3", error, StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_person_twice_under_the_same_team_is_not_an_error()
    {
        var result = TeamMappingCsv.Parse(
            """
            email,name,team
            ana@example-bank.test,Ana Silva,Payments Platform
            ana@example-bank.test,Ana Silva,Payments Platform
            """);

        Assert.True(result.IsValid);
        Assert.Single(result.Rows);
    }

    [Fact]
    public void A_file_without_a_team_column_is_rejected_with_the_format_it_expected()
    {
        var result = TeamMappingCsv.Parse("email,name\nana@example-bank.test,Ana Silva");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("email,name,team", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_problem_is_reported_at_once_rather_than_one_per_upload()
    {
        var result = TeamMappingCsv.Parse(
            """
            email,name,team
            ,Nobody,Payments Platform
            ben@example-bank.test,Ben Okafor,
            """);

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("email,name,team")]
    public void A_file_with_no_rows_is_rejected_rather_than_emptying_the_mapping(string csv)
    {
        var result = TeamMappingCsv.Parse(csv);

        Assert.False(result.IsValid);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public void A_team_name_identifies_a_team_consistently_whatever_the_file_looks_like()
    {
        // Overrides are recorded against a team id. If an id changed between imports, every
        // correction anybody had made would quietly point at a team that no longer exists.
        Assert.Equal(
            TeamIdentity.ForName("Payments Platform"),
            TeamIdentity.ForName("  payments platform  "));

        Assert.NotEqual(
            TeamIdentity.ForName("Payments Platform"),
            TeamIdentity.ForName("Core Banking"));
    }
}
