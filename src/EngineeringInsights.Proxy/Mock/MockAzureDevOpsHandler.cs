using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringInsights.Proxy.Mock;

/// <summary>
/// Answers Azure DevOps requests from <see cref="MockEstate"/>.
/// </summary>
/// <remarks>
/// <para>
/// The mock is an <see cref="HttpMessageHandler"/> rather than a stub of
/// <c>IAzureDevOpsClient</c>, which is the single most important decision in the MVP's test setup.
/// It means the real client, its URL building, its JSON deserialisation and its continuation-token
/// paging all run in mock mode exactly as they would against a real organisation. Stubbing one
/// level higher would have let me skip precisely the parts most likely to break first.
/// </para>
/// <para>
/// It pages two records at a time on purpose, so the paging loop is genuinely exercised by twelve
/// repositories rather than only by an organisation large enough to have a second page.
/// </para>
/// </remarks>
public sealed partial class MockAzureDevOpsHandler(int pageSize = 2) : HttpMessageHandler
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"/_apis/projects", RegexOptions.IgnoreCase)]
    private static partial Regex ProjectsRoute();

    [GeneratedRegex(@"/([^/]+)/_apis/git/repositories\?", RegexOptions.IgnoreCase)]
    private static partial Regex RepositoriesRoute();

    [GeneratedRegex(@"/_apis/git/repositories/([0-9a-f-]{36})/commits", RegexOptions.IgnoreCase)]
    private static partial Regex CommitsRoute();

    [GeneratedRegex(@"/_apis/git/repositories/([0-9a-f-]{36})/pullrequests", RegexOptions.IgnoreCase)]
    private static partial Regex PullRequestsRoute();

    [GeneratedRegex(@"/_apis/build/definitions\?repositoryId=([0-9a-f-]{36})", RegexOptions.IgnoreCase)]
    private static partial Regex PipelinesRoute();

    [GeneratedRegex(@"/_apis/distributedtask/environments/(\d+)/environmentdeploymentrecords", RegexOptions.IgnoreCase)]
    private static partial Regex DeploymentsRoute();

    [GeneratedRegex(@"/([^/]+)/_apis/distributedtask/environments\?", RegexOptions.IgnoreCase)]
    private static partial Regex EnvironmentsRoute();

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var url = request.RequestUri!.ToString();
        var skip = ContinuationOf(url);

        if (CommitsRoute().Match(url) is { Success: true } commits)
        {
            var repository = RepositoryById(commits.Groups[1].Value);

            // The deliberate failure. A repository whose commits cannot be read must report
            // Unknown, and the only way to be sure of that is to make it actually fail.
            if (repository?.FailsCollection is true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("""{"message":"TF400898: An internal error occurred."}""")
                });
            }

            return Page(
                (repository?.CommitDaysAgo ?? [])
                    .Select((days, index) => new
                    {
                        commitId = $"{repository!.Name}-{index}".GetHashCode(StringComparison.Ordinal)
                            .ToString("x8", System.Globalization.CultureInfo.InvariantCulture),
                        author = new
                        {
                            email = AuthorFor(repository, index),
                            name = AuthorFor(repository, index),
                            date = MockEstate.AsOf.AddDays(-days)
                        }
                    })
                    .ToList(),
                skip);
        }

        if (PullRequestsRoute().Match(url) is { Success: true } pullRequests)
        {
            var repository = RepositoryById(pullRequests.Groups[1].Value);

            return Page(
                (repository?.Approvals ?? [])
                    .Select((approval, index) => new
                    {
                        pullRequestId = index + 1,
                        closedDate = MockEstate.AsOf.AddDays(-approval.DaysAgo),
                        reviewers = new[]
                        {
                            new
                            {
                                uniqueName = MockEstate.Teams[approval.TeamIndex]
                                    .Members[index % MockEstate.Teams[approval.TeamIndex].Members.Count].Email,
                                displayName = MockEstate.Teams[approval.TeamIndex]
                                    .Members[index % MockEstate.Teams[approval.TeamIndex].Members.Count].Name,
                                vote = 10
                            }
                        }
                    })
                    .ToList(),
                skip);
        }

        if (PipelinesRoute().Match(url) is { Success: true } pipelines)
        {
            var repository = RepositoryById(pipelines.Groups[1].Value);

            // One pipeline per repository that has environments. This is the join that attributes
            // a deployment to a repository, and it is single-hop by nature: a pipeline that checks
            // out other repositories as resources cannot be resolved through any API.
            var definitions = repository is null || repository.Environments.Count == 0
                ? new[] { new { id = 0, name = string.Empty } }.Take(0).ToList()
                : [new { id = PipelineIdFor(repository.Id), name = $"{repository.Name}-ci" }];

            return Page(definitions, skip);
        }

        if (DeploymentsRoute().Match(url) is { Success: true } deployments)
        {
            var environmentId = int.Parse(deployments.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

            return Page(
                MockEstate.Repositories
                    .Where(repository => repository.Environments
                        .Select((_, index) => EnvironmentIdFor(repository.Project, repository, index))
                        .Contains(environmentId))
                    .Select(repository => new
                    {
                        definitionId = PipelineIdFor(repository.Id),
                        result = "succeeded",
                        finishTime = MockEstate.AsOf.AddDays(-3)
                    })
                    .ToList(),
                skip);
        }

        if (EnvironmentsRoute().Match(url) is { Success: true } environments)
        {
            var project = Uri.UnescapeDataString(environments.Groups[1].Value);

            return Page(
                MockEstate.Repositories
                    .Where(repository => repository.Project == project)
                    .SelectMany(repository => repository.Environments
                        .Select((name, index) => new
                        {
                            id = EnvironmentIdFor(project, repository, index),
                            name
                        }))
                    .ToList(),
                skip);
        }

        if (RepositoriesRoute().Match(url) is { Success: true } repositories)
        {
            var project = Uri.UnescapeDataString(repositories.Groups[1].Value);

            return Page(
                MockEstate.Repositories
                    .Where(repository => repository.Project == project)
                    .Select(repository => new
                    {
                        id = repository.Id,
                        name = repository.Name,
                        defaultBranch = "refs/heads/main",
                        isDisabled = repository.IsDisabled,
                        size = 1024,
                        project = new { name = repository.Project }
                    })
                    .ToList(),
                skip);
        }

        if (ProjectsRoute().IsMatch(url))
        {
            return Page(
                MockEstate.Projects.Select(name => new { id = Guid.Empty, name }).ToList(), skip);
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent($$"""{"message":"No mock route for {{url}}"}""")
        });
    }

    private static string AuthorFor(MockRepository repository, int index)
    {
        // Commits are attributed to the team that approves, where there is one, so the fixture
        // stays internally consistent. Where there is none, an unresolvable address — which is
        // realistic, and exercises the unresolved-approver path.
        if (repository.Approvals.Count == 0)
        {
            return $"former.employee{index}@example-bank.test";
        }

        var team = MockEstate.Teams[repository.Approvals[0].TeamIndex];

        return team.Members[index % team.Members.Count].Email;
    }

    private static MockRepository? RepositoryById(string id) =>
        Guid.TryParse(id, out var parsed)
            ? MockEstate.Repositories.FirstOrDefault(repository => repository.Id == parsed)
            : null;

    private static int PipelineIdFor(Guid repositoryId) =>
        Math.Abs(repositoryId.GetHashCode()) % 100_000;

    private static int EnvironmentIdFor(string project, MockRepository repository, int index) =>
        Math.Abs(HashCode.Combine(project, repository.Id, index)) % 100_000;

    private static int ContinuationOf(string url)
    {
        var match = Regex.Match(url, @"continuationToken=(\d+)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

        return match.Success
            ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
            : 0;
    }

    /// <summary>
    /// Serves one page and sets a continuation token only when more records remain.
    /// </summary>
    /// <remarks>
    /// Azure DevOps puts the token in a response header, not in the body. Reproducing that detail
    /// is the whole reason this mock exists at the transport.
    /// </remarks>
    private Task<HttpResponseMessage> Page<T>(IReadOnlyList<T> all, int skip)
    {
        var page = all.Skip(skip).Take(pageSize).ToList();

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { count = page.Count, value = page }, Json),
                System.Text.Encoding.UTF8,
                "application/json")
        };

        if (skip + page.Count < all.Count)
        {
            response.Headers.Add("x-ms-continuationtoken", (skip + page.Count).ToString(
                System.Globalization.CultureInfo.InvariantCulture));
        }

        return Task.FromResult(response);
    }
}
