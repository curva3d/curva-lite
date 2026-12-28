using System.Globalization;
using System.Text.Json.Nodes;

namespace CurvaLite.UI;

/// <summary>What the properties of a roof show of the slope of its edges: only the edges that have their own angle, since the
/// others have the roof's slope.</summary>
internal static class EdgeSlopeText
{
    /// <summary>The edges with their own angle, as "Edge 1: 30°, Edge 3: 90°", or a plain sentence when every edge has the roof's slope.</summary>
    /// <param name="value">The saved edge slopes: each an object with edge and angle, or a pair of an edge and an angle.</param>
    public static string Of(JsonNode? value)
    {
        List<(int Edge, double Angle)> own = [];
        foreach (JsonNode? item in value?.AsArray() ?? [])
        {
            if (Read(item) is { } pair)
            {
                own.Add(pair);
            }
        }
        if (own.Count == 0)
        {
            return "All edges have the slope of the roof.";
        }
        return string.Join(", ", own.OrderBy(p => p.Edge).Select(p =>
            $"Edge {p.Edge}: {p.Angle.ToString("0.######", CultureInfo.CurrentCulture)}°"));
    }

    /// <summary>One saved edge slope, or null when it is not one.</summary>
    private static (int Edge, double Angle)? Read(JsonNode? item) => item switch
    {
        JsonObject o when o["edge"] is not null && o["angle"] is not null => (o["edge"]!.GetValue<int>(), o["angle"]!.GetValue<double>()),
        JsonArray a when a.Count == 2 => (a[0]!.GetValue<int>(), a[1]!.GetValue<double>()),
        _ => null,
    };
}
