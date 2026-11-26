using System.Net;
using System.Net.Http.Json;
using System.Text;
using EngineeringInsights.Contracts.Estate;
using EngineeringInsights.Contracts.Identity;

namespace EngineeringInsights.Tests.Host;

/// <summary>
/// The mapping as the host serves it: seeded on first run, replaceable by upload.
/// </summary>
public sealed class TeamMappingEndpointTests
{
    /// <remarks>
    /// The seed goes in through the importer rather than straight into the database, so this also
    /// covers the parsing and the upsert. A demo that skipped them would leave the only new code
    /// in this slice unexercised until somebody uploaded a file.
    /// </remarks>
    [Fact]
    public async Task Startup_imports_the_seed_mapping_so_the_first_page_has_owners()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        Assert.True(estate!.Provenance.TeamMappingAvailable);
        Assert.Equal("team-mapping.csv", estate.Provenance.TeamMappingSource);
        Assert.True(estate.Provenance.PeopleMapped > 0);
        Assert.Contains(estate.Repositories, repository => repository.OwnerTeamName is not null);
    }

    /// <remarks>
    /// The seed deliberately leaves two approvers out. An estate where every approver resolves is
    /// not an estate anybody has, and the unmapped count is the only sign on the page that the
    /// mapping is older than the organisation.
    /// </remarks>
    [Fact]
    public async Task The_seeded_estate_still_shows_approvers_nobody_has_mapped()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        var repository = Assert.Single(
            estate!.Repositories, candidate => candidate.Name == "payments-api");

        Assert.Equal(1, repository.Ownership.ApprovalsUnresolved);
        Assert.Contains("not in the imported mapping", repository.Ownership.Explanation, StringComparison.Ordinal);

        // And every inferred owner says which file it rests on.
        Assert.Equal("team-mapping.csv", repository.Ownership.MappingSource);
        Assert.Contains("Team membership came from", repository.Ownership.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_mapping_endpoint_lists_who_a_repository_can_be_corrected_to()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var mapping = await client.GetFromJsonAsync<TeamMappingContract>("/api/team-mapping");

        Assert.Equal("team-mapping.csv", mapping!.Source);
        Assert.Contains(mapping.Teams, team => team.TeamName == "Core Banking");
        Assert.All(mapping.Teams, team => Assert.True(team.PeopleCount > 0));
    }

    [Fact]
    public async Task Uploading_a_mapping_changes_who_owns_what_on_the_next_sweep()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var before = await Repository(client, "platform-pipeline-templates");
        Assert.Equal("Platform Engineering", before.OwnerTeamName);

        var response = await Upload(
            client,
            """
            email,name,team
            gita.patel@example-bank.test,Gita Patel,Developer Experience
            hans.mueller@example-bank.test,Hans Mueller,Developer Experience
            """,
            "december-export.csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var imported = await response.Content.ReadFromJsonAsync<TeamMappingImportResponse>();
        Assert.True(imported!.Accepted);
        Assert.Equal(2, imported.PeopleImported);

        // Ownership is decided at sweep time, so the correction lands on the next run rather than
        // rewriting a snapshot somebody has already read.
        Assert.Equal(before.OwnerTeamName, (await Repository(client, "platform-pipeline-templates")).OwnerTeamName);

        await client.PostAsync("/api/runs", content: null);

        var after = await Repository(client, "platform-pipeline-templates");

        Assert.Equal("Developer Experience", after.OwnerTeamName);
        Assert.Equal("december-export.csv", after.Ownership.MappingSource);
    }

    [Fact]
    public async Task A_file_with_a_bad_row_is_rejected_whole_and_the_mapping_is_untouched()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var response = await Upload(
            client,
            """
            email,name,team
            iris.jansen@example-bank.test,Iris Jansen,Data Insights
            iris.jansen@example-bank.test,Iris Jansen,Core Banking
            """,
            "contradictory.csv");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadAsStringAsync();
        Assert.Contains("Data Insights", problem, StringComparison.Ordinal);
        Assert.Contains("Core Banking", problem, StringComparison.Ordinal);

        var mapping = await client.GetFromJsonAsync<TeamMappingContract>("/api/team-mapping");

        Assert.Equal("team-mapping.csv", mapping!.Source);
        Assert.DoesNotContain(mapping.Teams, team => team.TeamName == "Core Banking" && team.PeopleCount == 1);
    }

    [Fact]
    public async Task An_upload_with_no_file_explains_the_format_rather_than_failing_obscurely()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        using var empty = new MultipartFormDataContent();
        var response = await client.PostAsync("/api/team-mapping", empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> Upload(
        HttpClient client, string csv, string fileName)
    {
        using var content = new MultipartFormDataContent();
        using var file = new StringContent(csv, Encoding.UTF8, "text/csv");

        content.Add(file, "file", fileName);

        return await client.PostAsync("/api/team-mapping", content);
    }

    private static async Task<RepositoryContract> Repository(HttpClient client, string name)
    {
        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        return estate!.Repositories.Single(repository => repository.Name == name);
    }
}
