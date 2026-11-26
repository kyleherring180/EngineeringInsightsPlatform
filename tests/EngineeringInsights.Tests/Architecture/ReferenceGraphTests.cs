using System.Reflection;

namespace EngineeringInsights.Tests.Architecture;

/// <summary>
/// Pins the dependency direction between the projects.
/// </summary>
/// <remarks>
/// <para>
/// Separate projects only enforce a layering if something checks. Project references are
/// transitive, so Presentation can reach the database through Application and compile perfectly
/// happily — which means the structure is a convention until a test makes it a rule.
/// </para>
/// <para>
/// The direction is the point. Application declares what it needs in <c>Interfaces/</c> — the
/// platform client, the repositories — and Data and Proxy implement those ports, so the arrows
/// point inwards and the application can be tested with neither a database nor an HTTP client.
/// </para>
/// <para>
/// Worth noting what this test can and cannot see: the compiler emits an assembly reference only
/// for assemblies whose types are actually used, so an unused project reference is invisible here.
/// That is the right behaviour for this purpose — it checks what the code depends on, not what the
/// csproj happens to list.
/// </para>
/// </remarks>
public sealed class ReferenceGraphTests
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        // The domain depends on nothing. No EF, no HTTP, no ASP.NET — which is why the rules can
        // be tested without any of them.
        ["EngineeringInsights.Model"] = [],

        // The published API shapes stand alone, so a consumer can reference them without dragging
        // in the implementation.
        ["EngineeringInsights.Contracts"] = [],

        // Proxy implements the Azure DevOps port and knows nothing about storage.
        ["EngineeringInsights.Proxy"] =
            ["EngineeringInsights.Model", "EngineeringInsights.Application"],

        // Data implements the repository ports.
        ["EngineeringInsights.Data"] =
            ["EngineeringInsights.Model", "EngineeringInsights.Application"],

        // And Application depends on the domain alone. It names its infrastructure only as
        // interfaces, which is why swapping Entra ID for a CSV import changed the composition
        // and nothing that reasons.
        ["EngineeringInsights.Application"] = ["EngineeringInsights.Model"],

        // Presentation maps domain types to contracts. It must not reach past Application into the
        // database or the platform clients.
        ["EngineeringInsights.Presentation"] =
            ["EngineeringInsights.Application", "EngineeringInsights.Contracts", "EngineeringInsights.Model"]
    };

    [Theory]
    [InlineData("EngineeringInsights.Model")]
    [InlineData("EngineeringInsights.Contracts")]
    [InlineData("EngineeringInsights.Proxy")]
    [InlineData("EngineeringInsights.Data")]
    [InlineData("EngineeringInsights.Application")]
    [InlineData("EngineeringInsights.Presentation")]
    public void A_project_depends_only_on_what_it_is_allowed_to(string assemblyName)
    {
        var assembly = Assembly.Load(assemblyName);

        var actual = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("EngineeringInsights", StringComparison.Ordinal))
            .ToHashSet();

        var forbidden = actual.Except(Allowed[assemblyName]).ToList();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void The_domain_has_no_infrastructure_dependencies_at_all()
    {
        var referenced = Assembly.Load("EngineeringInsights.Model")
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .ToList();

        foreach (var infrastructure in new[]
            { "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "System.Net.Http" })
        {
            Assert.DoesNotContain(
                referenced,
                name => name.StartsWith(infrastructure, StringComparison.Ordinal));
        }
    }

    /// <remarks>
    /// The test that would have caught the old shape twice over: Application used
    /// <c>InsightsDbContext</c> directly, and caught <c>HttpRequestException</c> from the platform
    /// client. Both are infrastructure the application had no business naming — storage it does
    /// not choose, and a transport it does not speak.
    /// </remarks>
    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("System.Net.Http")]
    public void The_application_names_no_infrastructure(string infrastructure)
    {
        var referenced = Assembly.Load("EngineeringInsights.Application")
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .ToList();

        Assert.DoesNotContain(
            referenced,
            name => name.StartsWith(infrastructure, StringComparison.Ordinal));
    }

    [Fact]
    public void Application_does_not_reference_the_published_contracts()
    {
        // Otherwise an API shape becomes a constraint on internal refactoring, and the mapping
        // that is supposed to insulate the two stops insulating anything.
        var referenced = Assembly.Load("EngineeringInsights.Application")
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!);

        Assert.DoesNotContain("EngineeringInsights.Contracts", referenced);
    }
}
