using System.Globalization;
using EngineeringInsights.Proxy.Mock;

namespace EngineeringInsights.Tests.Support;

/// <summary>
/// The user-to-team CSV the tests import, built from the mock organisation.
/// </summary>
/// <remarks>
/// Generated from <see cref="MockEstate"/> rather than written out by hand, so that adding a
/// person to the fixture cannot silently leave the mapping behind — and so the two people left
/// out are visibly a decision rather than an oversight. They are the "approver nobody has
/// mapped" case: bots, contractors and anybody who joined since the last export.
/// </remarks>
internal static class TestTeamMapping
{
    internal static readonly string[] DeliberatelyUnmapped =
        ["chloe.dubois@example-bank.test", "jonas.berg@example-bank.test"];

    internal static int MappedPeople =>
        MockEstate.Teams.Sum(team => team.Members.Count(IsMapped));

    internal static string Csv()
    {
        var rows = MockEstate.Teams
            .SelectMany(team => team.Members
                .Where(IsMapped)
                .Select(person => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{person.Email},{person.Name},{team.Name}")));

        return string.Join("\n", ["email,name,team", .. rows]);
    }

    private static bool IsMapped(MockPerson person) =>
        !DeliberatelyUnmapped.Contains(person.Email, StringComparer.OrdinalIgnoreCase);
}
