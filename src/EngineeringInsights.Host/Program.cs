using EngineeringInsights.Application;
using EngineeringInsights.Application.Collection;
using EngineeringInsights.Data;
using EngineeringInsights.Host.Scheduling;
using EngineeringInsights.Host.Seeding;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Presentation;
using EngineeringInsights.Proxy;
using EngineeringInsights.Proxy.AzureDevOps;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var collectionOptions = builder.Configuration.GetSection("Collection").Get<CollectionOptions>()
    ?? new CollectionOptions();
var rules = builder.Configuration.GetSection("Rules").Get<InsightsRules>() ?? InsightsRules.Default;
var azureDevOps = builder.Configuration.GetSection("AzureDevOps").Get<AzureDevOpsOptions>()
    ?? new AzureDevOpsOptions();
var teamMapping = builder.Configuration.GetSection("TeamMapping").Get<TeamMappingOptions>()
    ?? new TeamMappingOptions();

var useMocks = collectionOptions.DataSource == DataSource.Mock;

// Fail at startup rather than halfway through the first sweep. A missing token is a configuration
// mistake, and discovering it at 2am in a scheduled job is the expensive way to find out.
if (!useMocks && string.IsNullOrWhiteSpace(azureDevOps.PersonalAccessToken))
{
    throw new InvalidOperationException(
        "AzureDevOps:PersonalAccessToken is required when Collection:DataSource is AzureDevOps.");
}

if (!useMocks && string.IsNullOrWhiteSpace(azureDevOps.Organization))
{
    throw new InvalidOperationException(
        "AzureDevOps:Organization is required when Collection:DataSource is AzureDevOps.");
}

// Each project registers its own types; this is where the four sides are put together and the
// only place that knows both a port and its adapter. The one decision taken here rather than
// inside them is `useMocks`, because whether this is a demonstration is exactly the kind of thing
// that must be visible in one readable place — in mock mode it swaps a single HTTP handler, and
// everything above it is the same code that would run against a real organisation.
builder.Services
    .AddApplication(collectionOptions, rules)
    .AddStorage(builder.Configuration.GetConnectionString("Insights"))
    .AddAzureDevOps(azureDevOps, useMocks)
    .AddApi();

builder.Services.AddSingleton(teamMapping);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<ScheduledSweep>();
builder.Services.AddOpenApi();

var app = builder.Build();

await app.Services.MigrateStorageAsync();

// Seeded before the first request, and only against mock data. Sweeping a real organisation on
// every process start would spend its API quota on each deployment and restart, which is exactly
// the kind of accidental cost a scheduled collector is supposed to avoid.
if (useMocks)
{
    using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(2));

    // The mapping first: a sweep that runs before it would resolve no approvers and write a run
    // full of unknown owners, which is what the page would then show until the next sweep.
    if (teamMapping.SeedOnStartupWhenEmpty)
    {
        await TeamMappingSeeder.SeedIfEmptyAsync(
            app.Services, teamMapping, app.Environment.ContentRootPath, startup.Token);
    }

    if (collectionOptions.SweepOnStartupWhenEmpty)
    {
        await ScheduledSweep.SeedIfEmptyAsync(app.Services, startup.Token);
    }
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();
app.MapOpenApi();
app.MapScalarApiReference();

app.MapGet("/health", (CollectionOptions options) => Results.Ok(new
{
    status = "ok",
    dataSource = options.DataSource.ToString(),
    isMockData = options.DataSource == DataSource.Mock
}));

await app.RunAsync();

// So the integration tests can boot the real host through WebApplicationFactory.
public partial class Program;
