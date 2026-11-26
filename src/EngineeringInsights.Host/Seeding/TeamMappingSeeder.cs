using EngineeringInsights.Application.Interfaces.Services;

namespace EngineeringInsights.Host.Seeding;

public sealed record TeamMappingOptions
{
    /// <summary>
    /// Imports the bundled mapping on startup when nothing has been imported yet.
    /// </summary>
    /// <remarks>
    /// So that a clone-and-run shows owners rather than an estate of unknowns. It only ever fires
    /// against mock data: seeding a real deployment with a file of invented people would be a
    /// quietly wrong answer on every repository, which is the failure this platform is built to
    /// avoid.
    /// </remarks>
    public bool SeedOnStartupWhenEmpty { get; init; } = true;

    public string SeedFile { get; init; } = "seed/team-mapping.csv";
}

/// <summary>
/// Imports the bundled demo mapping on first run.
/// </summary>
/// <remarks>
/// Through the importer rather than straight into the database, deliberately. Writing rows
/// directly would leave the parsing, the validation and the upsert — the only genuinely new code
/// in this slice — untouched by the demo, so the one path a reviewer would never see running is
/// the one most worth watching. It also means the seed file doubles as the documentation of the
/// format an upload has to follow.
/// </remarks>
internal static class TeamMappingSeeder
{
    internal static async Task SeedIfEmptyAsync(
        IServiceProvider services,
        TeamMappingOptions options,
        string contentRoot,
        CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();

        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(TeamMappingSeeder));

        var directory = scope.ServiceProvider.GetRequiredService<ITeamMappingDirectory>();

        if (!await directory.IsEmptyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (Locate(options.SeedFile, contentRoot) is not { } path)
        {
            logger.LogWarning(
                "No team mapping has been imported and the seed file {SeedFile} was not found, so "
                + "ownership will be reported as unknown until a CSV is uploaded.",
                options.SeedFile);

            return;
        }

        var csv = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);

        var importer = scope.ServiceProvider.GetRequiredService<ITeamMappingImporter>();

        var result = await importer
            .ImportAsync(csv, Path.GetFileName(path), cancellationToken)
            .ConfigureAwait(false);

        if (!result.Accepted)
        {
            // Loud, but not fatal. The platform works without a mapping — it says ownership is
            // unknown — and refusing to start would turn a bad demo file into an outage.
            logger.LogError(
                "The seed mapping {SeedFile} was rejected: {Errors}",
                path, string.Join(" ", result.Errors));
        }
    }

    /// <summary>
    /// The content root when running the host, the output directory when running from tests.
    /// </summary>
    private static string? Locate(string seedFile, string contentRoot)
    {
        if (Path.IsPathRooted(seedFile))
        {
            return File.Exists(seedFile) ? seedFile : null;
        }

        foreach (var root in new[] { contentRoot, AppContext.BaseDirectory })
        {
            var candidate = Path.Combine(root, seedFile);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
