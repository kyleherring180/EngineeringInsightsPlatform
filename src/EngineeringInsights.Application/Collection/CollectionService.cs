using EngineeringInsights.Application.Interfaces.Proxy;
using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Model.Repositories;
using EngineeringInsights.Model.Rules;
using Microsoft.Extensions.Logging;

namespace EngineeringInsights.Application.Collection;

/// <summary>
/// One sweep: read the platform, apply the rules, write a snapshot per repository.
/// </summary>
public sealed class CollectionService(
    ICollectionRunRepository runs,
    IOwnershipOverrideRepository overrides,
    IAzureDevOpsClient platform,
    ITeamMappingDirectory mapping,
    InsightsRules rules,
    CollectionOptions options,
    ILogger<CollectionService> logger) : ICollectionService
{
    public async Task<CollectionResult> SweepAsync(
        DateTimeOffset asOf, CancellationToken cancellationToken = default)
    {
        var run = new CollectionRun(Guid.CreateVersion7(), options.DataSource, asOf);
        await runs.StartAsync(run, cancellationToken).ConfigureAwait(false);

        // Read once per sweep rather than per repository: the mapping is the same for all of
        // them. It is also read at the start and then held, so that every repository in a run is
        // judged against the same mapping even if somebody uploads a new file mid-sweep.
        var directory = await mapping.GetDirectoryAsync(cancellationToken).ConfigureAwait(false);

        run.UseTeamMapping(
            directory.MemberCount, directory.Provenance?.Source, directory.Provenance?.ImportedAt);

        // Overrides belong to repositories, not runs, so a correction made last week still
        // applies. The most recent correction per repository wins — a rule, so it is decided here
        // rather than hidden in a query.
        var declared = (await overrides.GetAllAsync(cancellationToken).ConfigureAwait(false))
            .GroupBy(correction => correction.RepositoryId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(d => d.DeclaredAt).First());

        var since = asOf.AddDays(-rules.ActivityWindowDays * 8);
        var snapshots = new List<RepositorySnapshot>();
        var failed = 0;

        var projects = await platform.GetProjectsAsync(cancellationToken).ConfigureAwait(false);

        foreach (var project in projects)
        {
            var repositories = await platform
                .GetRepositoriesAsync(project, cancellationToken)
                .ConfigureAwait(false);

            // Environments and their deployment records belong to the project, so they are read
            // once per project and joined locally.
            var environments = await LoadEnvironmentsAsync(project, cancellationToken)
                .ConfigureAwait(false);

            foreach (var repository in repositories)
            {
                var facts = await CollectAsync(
                    project, repository, environments, since, cancellationToken)
                    .ConfigureAwait(false);

                if (!facts.CollectionSucceeded)
                {
                    failed++;
                }

                snapshots.Add(RepositorySnapshot.Create(
                    run.Id,
                    facts,
                    directory,
                    declared.GetValueOrDefault(facts.RepositoryId),
                    rules,
                    asOf));
            }
        }

        run.Complete(asOf, snapshots.Count, failed);

        // The run and its snapshots land together. A half-written run read as current would look
        // like an estate that had mostly stopped being maintained.
        await runs.CompleteAsync(run, snapshots, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Run {Run} swept {Projects} project(s) and {Repositories} repositories "
            + "({Failed} failed) from {DataSource}.",
            run.Id, projects.Count, snapshots.Count, failed, options.DataSource);

        return new CollectionResult(
            run.Id, projects.Count, snapshots.Count, failed, directory.MemberCount, !directory.IsEmpty);
    }

    /// <summary>
    /// Collects one repository, converting a failure into a recorded Unknown.
    /// </summary>
    /// <remarks>
    /// The failure is contained per repository on purpose. One repository whose history cannot be
    /// read must not cost the other few thousand their verdicts, and it must still appear in the
    /// inventory — marked Unknown rather than silently absent, or worse, Dormant because its
    /// commit list came back empty.
    /// </remarks>
    private async Task<CollectedRepository> CollectAsync(
        string project,
        PlatformRepository repository,
        IReadOnlyDictionary<int, List<CollectedEnvironment>> environmentsByPipeline,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        try
        {
            var commits = await platform
                .GetCommitsAsync(project, repository.Id, since, cancellationToken)
                .ConfigureAwait(false);

            var approvals = await platform
                .GetApprovalsAsync(project, repository.Id, cancellationToken)
                .ConfigureAwait(false);

            var pipelines = await platform
                .GetPipelineIdsAsync(project, repository.Id, cancellationToken)
                .ConfigureAwait(false);

            var environments = pipelines
                .SelectMany(pipeline => environmentsByPipeline.GetValueOrDefault(pipeline, []))
                .DistinctBy(environment => environment.Id)
                .ToList();

            return new CollectedRepository(
                repository.Id,
                repository.Name,
                project,
                repository.DefaultBranch,
                repository.IsDisabled,
                CollectionSucceeded: true,
                commits,
                approvals,
                environments);
        }
        catch (PlatformUnavailableException error)
        {
            logger.LogWarning(
                error,
                "Collection failed for {Repository} in {Project}; it will be recorded as Unknown.",
                repository.Name, project);

            return CollectedRepository.Failed(repository.Id, repository.Name, project);
        }
    }

    /// <summary>
    /// Maps each pipeline to the environments it deploys to.
    /// </summary>
    /// <remarks>
    /// This is the single-hop join that attributes a deployment to a repository: a deployment
    /// record names the pipeline, and a pipeline belongs to the repository holding its definition.
    /// A pipeline that checks out other repositories as resources breaks the chain and no API
    /// resolves it, so those repositories are under-attributed. Disclosed rather than guessed at.
    /// </remarks>
    private async Task<Dictionary<int, List<CollectedEnvironment>>> LoadEnvironmentsAsync(
        string project, CancellationToken cancellationToken)
    {
        var byPipeline = new Dictionary<int, List<CollectedEnvironment>>();

        try
        {
            var environments = await platform
                .GetEnvironmentsAsync(project, cancellationToken)
                .ConfigureAwait(false);

            foreach (var environment in environments)
            {
                var deployments = await platform
                    .GetDeploymentsAsync(project, environment.Id, cancellationToken)
                    .ConfigureAwait(false);

                // An unrecorded outcome still counts. A deployment the platform did not finish
                // writing down is not evidence that the repository never reached that
                // environment, and reading it as one would shrink the set of repositories we
                // believe are live — the wrong direction to be wrong in.
                foreach (var deployment in deployments
                    .Where(deployment => deployment.Outcome is not DeploymentOutcome.Failed))
                {
                    if (!byPipeline.TryGetValue(deployment.PipelineId, out var list))
                    {
                        byPipeline[deployment.PipelineId] = list = [];
                    }

                    list.Add(environment);
                }
            }
        }
        catch (PlatformUnavailableException error)
        {
            // Production reach is lost for this project; maintenance and ownership are not,
            // because they rest on different data.
            logger.LogWarning(
                error,
                "Environment collection failed for {Project}; production reach will be unavailable "
                + "for its repositories.",
                project);
        }

        return byPipeline;
    }
}
