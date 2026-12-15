using System.Text.Json.Nodes;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets the user pick curves or surfaces to make objects from, while the views show those objects.</summary>
internal static class CurvePicking
{
    /// <param name="doc">The document.</param>
    /// <param name="prompt">What to ask.</param>
    /// <param name="filter">What can be picked.</param>
    /// <param name="form">The panel with the settings, when there is one.</param>
    /// <param name="preview">Where the objects are drawn.</param>
    /// <param name="show">Shows the objects for what is selected now.</param>
    /// <returns>What the user picked. Empty when the user stops.</returns>
    public static GeometryBase[] Pick(
        RhinoDoc doc, string prompt, ObjectType filter, InsertWindow? form, PreviewConduit preview, Action show)
    {
        // What was selected before does not count, and has to be free to be picked.
        doc.Objects.UnselectAll();
        using GetObject get = new();
        get.SetCommandPrompt(prompt);
        get.GeometryFilter = filter;
        get.SubObjectSelect = false;
        get.EnablePreSelect(false, true);
        void Selected(object? sender, RhinoObjectSelectionEventArgs e) => show();
        void SettingChanged(SettingField field, JsonNode? value) => show();
        RhinoDoc.SelectObjects += Selected;
        RhinoDoc.DeselectObjects += Selected;
        if (form is not null)
        {
            form.Settings.Changed += SettingChanged;
        }
        try
        {
            get.GetMultiple(1, 0);
            return get.CommandResult() == Rhino.Commands.Result.Success
                ? [.. get.Objects().Select(o => o.Object()?.Geometry).OfType<GeometryBase>()] : [];
        }
        finally
        {
            RhinoDoc.SelectObjects -= Selected;
            RhinoDoc.DeselectObjects -= Selected;
            if (form is not null)
            {
                form.Settings.Changed -= SettingChanged;
            }
            preview.Clear();
            doc.Objects.UnselectAll();
        }
    }

    /// <summary>What is selected now.</summary>
    public static IEnumerable<GeometryBase> Selected(RhinoDoc doc) => doc.Objects.GetSelectedObjects(false, false).Select(o => o.Geometry);

    public static bool IsLevel(GeometryBase shape, RhinoDoc doc)
    {
        BoundingBox box = shape.GetBoundingBox(true);
        return box.Max.Z - box.Min.Z <= doc.ModelAbsoluteTolerance;
    }

    /// <summary>The straight pieces of a curve in their order, with null for each piece that is not straight.</summary>
    public static IEnumerable<Line?> Pieces(Curve curve, double tolerance)
    {
        if (curve.TryGetPolyline(out Polyline points))
        {
            return points.GetSegments().Select(l => (Line?)l);
        }
        if (curve is PolyCurve several)
        {
            return several.DuplicateSegments().SelectMany(piece => Pieces(piece, tolerance));
        }
        return [curve.IsLinear(tolerance) ? new Line(curve.PointAtStart, curve.PointAtEnd) : null];
    }
}

/// <summary>Counts what cannot become an object and why, for one message.</summary>
internal sealed class Skipped
{
    private readonly List<(string One, string More)> reasons = [];

    public void Clear() => reasons.Clear();

    public void Add(string one, string more) => reasons.Add((one, more));

    /// <summary>How much was skipped and why, or null.</summary>
    public string? Message() => reasons.Count == 0 ? null
        : $"Skipped: {string.Join("; ", reasons.GroupBy(r => r).Select(g => g.Count() == 1 ? $"1 {g.Key.One}" : $"{g.Count()} {g.Key.More}"))}.";
}
