using System.Net;
using System.Net.Http.Json;
using EngineeringInsights.Contracts.Estate;
using EngineeringInsights.Contracts.Ownership;
using EngineeringInsights.Contracts.Runs;

namespace EngineeringInsights.Tests.Host;

public sealed class HostIntegrationTests
{
    [Fact]
    public async Task Health_says_whether_the_data_is_mocked()
    {
        using var factory = new InsightsAppFactory(sweepOnStartup: false);
        using var client = factory.CreateClient();

        var response = await client.GetStringAsync("/health");

        Assert.Contains("\"isMockData\":true", response, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Before_any_sweep_the_estate_explains_itself_rather_than_returning_nothing()
    {
        // An empty list would read as an organisation with no repositories, which is a different
        // and far more alarming answer than "nothing has been collected yet".
        using var factory = new InsightsAppFactory(sweepOnStartup: false);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/estate");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("collected", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Startup_sweeps_once_so_the_page_is_populated_on_first_run()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        Assert.NotNull(estate);
        Assert.Equal(13, estate.Summary.RepositoriesTotal);
        Assert.True(estate.Provenance.IsMockData);
    }

    [Fact]
    public async Task The_estate_carries_a_verdict_and_an_explanation_for_every_repository()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        Assert.All(estate!.Repositories, repository =>
        {
            Assert.False(string.IsNullOrWhiteSpace(repository.MaintenanceStatus));
            Assert.False(string.IsNullOrWhiteSpace(repository.Maintenance.Explanation));
            Assert.False(string.IsNullOrWhiteSpace(repository.Ownership.Explanation));
            Assert.False(string.IsNullOrWhiteSpace(repository.Production.Explanation));
        });
    }

    /// <remarks>
    /// The structural guarantee behind the no-score decision: nothing in the published contract can
    /// be averaged into a repository health figure, so the thing the design refuses to build cannot
    /// be reassembled downstream from what the API serves.
    /// </remarks>
    [Fact]
    public async Task Nothing_in_the_published_contract_is_a_score()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var json = await client.GetStringAsync("/api/estate");

        foreach (var forbidden in new[] { "score", "rating", "grade", "health", "percentile", "rank" })
        {
            Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Filters_narrow_the_estate_and_a_bad_filter_explains_the_valid_values()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var dormant = await client.GetFromJsonAsync<EstateResponse>("/api/estate?status=Dormant");
        Assert.All(dormant!.Repositories, repository => Assert.Equal("Dormant", repository.MaintenanceStatus));

        var unowned = await client.GetFromJsonAsync<EstateResponse>("/api/estate?unowned=true");
        Assert.All(unowned!.Repositories, repository => Assert.Null(repository.OwnerTeamId));
        Assert.NotEmpty(unowned.Repositories);

        var bad = await client.GetAsync("/api/estate?status=Abandoned");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("Dormant", await bad.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_correction_changes_the_owner_on_the_next_sweep_and_nothing_else()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var unowned = await client.GetFromJsonAsync<EstateResponse>("/api/estate?unowned=true");

        var target = unowned!.Repositories
            .First(repository => repository.ProductionReach == "ReachesProduction");

        var owner = (await client.GetFromJsonAsync<EstateResponse>("/api/estate"))!
            .Repositories
            .First(repository => repository.OwnerTeamId is not null);

        var declared = await client.PostAsJsonAsync(
            $"/api/repositories/{target.RepositoryId}/owner",
            new DeclareOwnerRequest
            {
                TeamId = owner.OwnerTeamId!.Value,
                TeamName = owner.OwnerTeamName!,
                DeclaredBy = "architect@example-bank.test",
                Reason = "Adopted by us during the mainframe decommissioning programme."
            });

        Assert.Equal(HttpStatusCode.Created, declared.StatusCode);

        // A correction records an input, not a verdict, so it applies on the next sweep.
        Assert.Equal(
            HttpStatusCode.Created,
            (await client.PostAsync("/api/runs", content: null)).StatusCode);

        var detail = await client.GetFromJsonAsync<RepositoryDetailResponse>(
            $"/api/repositories/{target.RepositoryId}");

        Assert.Equal(owner.OwnerTeamId, detail!.Repository.OwnerTeamId);
        Assert.Equal("Declared", detail.Repository.Ownership.Source);

        // Correcting the owner answered the ownership question and left the others alone.
        Assert.Equal(target.MaintenanceStatus, detail.Repository.MaintenanceStatus);
        Assert.Equal(target.ProductionReach, detail.Repository.ProductionReach);

        // And the reason is kept, because the pattern of corrections is the only real measure of
        // how good the inference is.
        Assert.Contains(detail.Overrides, declaredOwner => declaredOwner.Reason.Contains("decommissioning"));
    }

    [Fact]
    public async Task A_correction_without_a_reason_is_rejected()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");
        var target = estate!.Repositories[0];

        var response = await client.PostAsJsonAsync(
            $"/api/repositories/{target.RepositoryId}/owner",
            new DeclareOwnerRequest
            {
                TeamId = Guid.CreateVersion7(),
                TeamName = "Somebody",
                DeclaredBy = "architect@example-bank.test",
                Reason = "mine"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Each_sweep_adds_a_run_and_the_history_of_a_repository_grows()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        await client.PostAsync("/api/runs", content: null);

        var runs = await client.GetFromJsonAsync<List<RunContract>>("/api/runs");

        Assert.True(runs!.Count >= 2, "The startup sweep plus one manual sweep is at least two runs.");
        Assert.All(runs, run => Assert.True(run.IsMockData));

        var estate = await client.GetFromJsonAsync<EstateResponse>("/api/estate");

        var detail = await client.GetFromJsonAsync<RepositoryDetailResponse>(
            $"/api/repositories/{estate!.Repositories[0].RepositoryId}");

        Assert.True(detail!.History.Count >= 2);
    }

    [Fact]
    public async Task An_unknown_repository_is_a_404_rather_than_an_empty_object()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/repositories/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_dashboard_and_the_api_reference_are_both_served()
    {
        using var factory = new InsightsAppFactory();
        using var client = factory.CreateClient();

        foreach (var path in new[] { "/", "/app.css", "/app.js", "/scalar/v1", "/openapi/v1.json" })
        {
            var response = await client.GetAsync(path);
            Assert.True(response.IsSuccessStatusCode, $"{path} returned {response.StatusCode}");
        }

        // The page must say so. A demonstration mistaken for production data is worse than none.
        Assert.Contains("Mock data", await client.GetStringAsync("/app.js"), StringComparison.Ordinal);
    }
}
