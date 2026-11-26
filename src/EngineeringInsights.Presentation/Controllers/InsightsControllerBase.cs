using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringInsights.Presentation.Controllers;

[ApiController]
public abstract class InsightsControllerBase : ControllerBase
{
    /// <summary>
    /// No completed sweep yet.
    /// </summary>
    /// <remarks>
    /// A 404 with an explanation rather than an empty estate. An empty list would look like an
    /// organisation with no repositories, which is a different and alarming answer.
    /// </remarks>
    protected ActionResult NoCompletedRun() =>
        Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "No completed collection run",
            detail: "Nothing has been collected yet. POST /api/runs to sweep now, or wait for the "
                + "scheduled sweep.");

    /// <summary>Parses an enum from the query string, or explains what the valid values are.</summary>
    protected bool TryParseFilter<T>(string? value, out T? parsed, out ActionResult? error)
        where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = null;
            error = null;
            return true;
        }

        if (Enum.TryParse<T>(value, ignoreCase: true, out var result))
        {
            parsed = result;
            error = null;
            return true;
        }

        parsed = null;
        error = ValidationProblem(
            $"Unknown {typeof(T).Name} '{value}'. Valid values: {string.Join(", ", Enum.GetNames<T>())}.");
        return false;
    }
}
