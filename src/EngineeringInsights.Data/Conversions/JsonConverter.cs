using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EngineeringInsights.Data.Conversions;

/// <summary>
/// Stores an evidence record as JSON in one column.
/// </summary>
/// <remarks>
/// The rule I applied: anything the UI filters or groups by gets its own column, and anything that
/// is only ever displayed gets JSON. Status, owner and production reach are filtered, so they are
/// columns. The evidence behind them is read and shown but never queried, so normalising it would
/// have bought three extra tables and a join to populate one detail panel.
/// </remarks>
internal sealed class JsonConverter<T>()
    : ValueConverter<T, string>(
        value => JsonSerializer.Serialize(value, Options),
        text => JsonSerializer.Deserialize<T>(text, Options)!)
    where T : class
{
    internal static readonly JsonSerializerOptions Options =
        new(JsonSerializerDefaults.Web) { WriteIndented = false };
}

/// <summary>
/// Change tracking for a JSON column.
/// </summary>
/// <remarks>
/// Without this, EF compares by reference and would either miss a change or rewrite the row every
/// time. Comparing the serialised form is slower than a field-by-field comparison and perfectly
/// adequate at this size.
/// </remarks>
internal sealed class JsonComparer<T>()
    : ValueComparer<T>(
        (left, right) => JsonSerializer.Serialize(left, JsonConverter<T>.Options)
            == JsonSerializer.Serialize(right, JsonConverter<T>.Options),
        instance => JsonSerializer.Serialize(instance, JsonConverter<T>.Options).GetHashCode(StringComparison.Ordinal))
    where T : class;
