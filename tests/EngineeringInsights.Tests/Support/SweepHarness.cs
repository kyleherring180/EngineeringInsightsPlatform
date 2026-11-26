using EngineeringInsights.Application.Collection;
using EngineeringInsights.Application.Identity;
using EngineeringInsights.Application.Ownership;
using EngineeringInsights.Application.Queries;
using EngineeringInsights.Data;
using EngineeringInsights.Data.Repositories;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Proxy.AzureDevOps;
using EngineeringInsights.Proxy.Mock;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EngineeringInsights.Tests.Support;

/// <summary>
/// The whole pipeline wired as the host wires it, over in-memory SQLite.
/// </summary>
/// <remarks>
/// <para>
/// The real client runs over the real mock transport, so these tests exercise URL building, JSON
/// deserialisation and paging. That is the point of mocking at the HTTP boundary: the test setup
/// and the production setup differ by one handler.
/// </para>
/// <para>
/// Team membership arrives the way it does in the running host — through the importer, from a
/// CSV — rather than being written into the tables directly, so a sweep here covers the parsing
/// and the upsert as well as the rules.
/// </para>
/// </remarks>
internal sealed class SweepHarness : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _platformClient;

    internal SweepHarness(bool teamMappingImported = true, InsightsRules? rules = null)
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        Database = new InsightsDbContext(
            new DbContextOptionsBuilder<InsightsDbContext>().UseSqlite(_connection).Options);

        Database.Database.EnsureCreated();

        _platformClient = new HttpClient(new MockAzureDevOpsHandler())
        {
            BaseAddress = new Uri("https://dev.azure.com/")
        };

        Rules = rules ?? InsightsRules.Default;

        // The adapters the host would register, over the same in-memory database.
        var runs = new CollectionRunRepository(Database);
        var snapshots = new RepositorySnapshotRepository(Database);
        var corrections = new OwnershipOverrideRepository(Database);
        var mapping = new TeamMappingRepository(Database);

        Mapping = new TeamMappingDirectory(mapping);

        Importer = new TeamMappingImporter(
            mapping, TimeProvider.System, NullLogger<TeamMappingImporter>.Instance);

        if (teamMappingImported)
        {
            // Blocking in a constructor, which a harness can afford and a host could not. The
            // alternative is an async factory on every test for one line of setup.
            Importer
                .ImportAsync(TestTeamMapping.Csv(), "team-mapping.csv", CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }

        Collection = new CollectionService(
            runs,
            corrections,
            new AzureDevOpsClient(_platformClient, new AzureDevOpsOptions { Organization = "example-bank" }),
            Mapping,
            Rules,
            new CollectionOptions { DataSource = DataSource.Mock },
            NullLogger<CollectionService>.Instance);

        Estate = new EstateQueryService(runs, snapshots);

        Overrides = new OwnershipOverrideService(
            corrections, snapshots, TimeProvider.System, NullLogger<OwnershipOverrideService>.Instance);
    }

    internal DateTimeOffset AsOf => MockEstate.AsOf;

    internal InsightsRules Rules { get; }

    internal InsightsDbContext Database { get; }

    internal TeamMappingDirectory Mapping { get; }

    internal TeamMappingImporter Importer { get; }

    internal CollectionService Collection { get; }

    internal EstateQueryService Estate { get; }

    internal OwnershipOverrideService Overrides { get; }

    internal Task<CollectionResult> SweepAsync() =>
        Collection.SweepAsync(AsOf, CancellationToken.None);

    internal Guid RepositoryId(string name) =>
        MockEstate.Repositories.Single(repository => repository.Name == name).Id;

    public void Dispose()
    {
        Database.Dispose();
        _connection.Dispose();
        _platformClient.Dispose();
    }
}
