using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>Edits for doors, windows and openings that get their shape from a closed curve. Distances are in metres.</summary>
internal static class ShapeEdits
{
    /// <summary>Place a window by the corners of a closed curve with straight sides. The curve gives its shape, size, direction and height.</summary>
    public static JsonObject AddFromCurve(
        ObjectKind kind, Guid id, IEnumerable<double[]> corners, JsonObject settings, SeenWalls? seen = null) =>
        Edits.Make("add_door_from_curve", id, ("kind", kind.Key()), ("corners", new JsonArray([.. corners.Select(c => Edits.Numbers(c))])),
            ("settings", settings.DeepClone()), Edits.Heights(seen), Edits.Hidden(seen));
}
