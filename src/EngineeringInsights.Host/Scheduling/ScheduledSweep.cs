using EngineeringInsights.Application.Collection;
using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;

namespace EngineeringInsights.Host.Scheduling;

/// <summary>
/// Runs the sweep on a timer.
/// </summary>
/// <remarks>
/// <para>
/// Scheduled rather than event-driven, which is the main data-collection decision in the design.
/// Ownership and maintenance status move over weeks: a team does not change hands between lunch
/// and dinner, and a repository does not become dormant in an afternoon. Reacting to every push
/// and pull-request event would mean far more API traffic and far more moving parts to learn
/// nothing sooner.
/// </para>
/// <para>
/// It also keeps us well inside platform rate limits, which matters because the real estate this
/// is aimed at has thousands of repositories rather than thirteen.
/// </para>
/// <para>
/// A timer in-process is the MVP's version of a cron job. In production this belongs outside the
/// web host — a scheduled job or a container that exits — so that collection does not stop when
/// somebody restarts the API, and so two instances cannot sweep at once.
/// </para>
/// </remarks>
internal sealed class ScheduledSweep(
    IServiceProvider services,
    CollectionOptions options,
    TimeProvider clock,
    ILogger<ScheduledSweep> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Seeding the first snapshot is deliberately not done here. A BackgroundService runs
        // alongside the web host rather than before it, so the first request can arrive before the
        // first sweep finishes — and the page would show "nothing collected yet", which reads as an
        // organisation with no repositories. Program.cs awaits the initial sweep instead; this
        // service owns only the recurring schedule.
        using var timer = new PeriodicTimer(options.SweepInterval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await SweepAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sweeps once if nothing has ever been collected, so a clone-and-run lands on a populated page.
    /// </summary>
    /// <remarks>
    /// Awaited by the host before it serves traffic, and bounded: a sweep that hangs should fail
    /// the start loudly rather than leave a process up and serving nothing.
    /// </remarks>
    internal static async Task SeedIfEmptyAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();

        var runs = scope.ServiceProvider.GetRequiredService<ICollectionRunRepository>();

        if ((await runs.GetRecentAsync(1, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return;
        }

        var collection = scope.ServiceProvider.GetRequiredService<ICollectionService>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        await collection.SweepAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = services.CreateScope();
            var collection = scope.ServiceProvider.GetRequiredService<ICollectionService>();

            await collection.SweepAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception error)
        {
            // A failed sweep must not take the host down with it: the previous snapshot is still
            // perfectly serviceable, and the next sweep will try again.
            logger.LogError(error, "The scheduled sweep failed. The last good snapshot is still served.");
        }
    }
}
