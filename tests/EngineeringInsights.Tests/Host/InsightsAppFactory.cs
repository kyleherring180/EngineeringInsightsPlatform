using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EngineeringInsights.Tests.Host;

/// <summary>
/// Boots the real host in mock mode against a throwaway database file.
/// </summary>
/// <remarks>
/// The real Program, the real middleware, the real controllers and the real migration. Only the
/// HTTP transports are mocked, which is the same substitution the host itself makes — so these
/// tests cover the composition rather than a parallel wiring built for testing.
/// </remarks>
internal sealed class InsightsAppFactory(bool sweepOnStartup = true)
    : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"insights-tests-{Guid.CreateVersion7()}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Production");

        // UseSetting rather than ConfigureAppConfiguration: the latter is applied before the
        // host adds appsettings.json, so the file won and every test quietly shared the host's own
        // database file. That is also why a test asking for no startup sweep still found a
        // populated estate.
        builder.UseSetting("ConnectionStrings:Insights", $"Data Source={_databasePath}");
        builder.UseSetting("Collection:DataSource", "Mock");
        builder.UseSetting("Collection:SweepOnStartupWhenEmpty", sweepOnStartup ? "true" : "false");

        // Long enough that the periodic timer never fires mid-test and makes it flaky.
        builder.UseSetting("Collection:SweepInterval", "1.00:00:00");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            foreach (var suffix in new[] { "", "-shm", "-wal" })
            {
                File.Delete(_databasePath + suffix);
            }
        }
    }
}
