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
    /// <param name="before">What was selected before the command. When it has something that can be picked, that is the answer.</param>
    /// <param name="form">The panel with the settings, when there is one.</param>
    /// <param name="preview">Where the objects are drawn.</param>
    /// <param name="show">Shows the objects for what is selected now.</param>
    /// <param name="isOne">Whether one is enough, so that the question ends without Enter.</param>
    /// <returns>What the user picked. Empty when the user stops.</returns>
    public static GeometryBase[] Pick(
        RhinoDoc doc, string prompt, ObjectType filter, SelectedBefore before, InsertWindow? form, PreviewConduit preview, Action show,
        bool isOne = false)
    {
        GeometryBase[] already = before.Take(filter);
        // The rest of what was selected does not count, and has to be free to be picked.
        doc.Objects.UnselectAll();
        if (already.Length > 0)
        {
            return already;
        }
        using GetObject get = new();
        get.SetCommandPrompt(prompt);
        get.GeometryFilter = filter;
        get.SubObjectSelect = false;
        get.EnablePreSelect(false, true);
        void Selected(object? sender, RhinoObjectSelectionEventArgs e) => show();
        RhinoDoc.SelectObjects += Selected;
        RhinoDoc.DeselectObjects += Selected;
        if (form is not null)
        {
            form.Changed += show;
        }
        try
        {
            get.AcceptCustomMessage(true);
            // A changed setting changes nothing in this question, so what is selected stays.
            get.DeselectAllBeforePostSelect = false;
            get.EnableClearObjectsOnEntry(false);
            while (get.GetMultiple(1, isOne ? 1 : 0) == Rhino.Input.GetResult.CustomMessage)
            {
                if (form?.HasWanted == true)
                {
                    return [];
                }
            }
            return get.CommandResult() == Rhino.Commands.Result.Success
                ? [.. get.Objects().Select(o => o.Object()?.Geometry).OfType<GeometryBase>()] : [];
        }
        finally
        {
            RhinoDoc.SelectObjects -= Selected;
            RhinoDoc.DeselectObjects -= Selected;
            if (form is not null)
            {
                form.Changed -= show;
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

/// <summary>
/// What the user selected before a command started. The command uses it as soon as it wants something of that kind, and only
/// once, so that a next question is a real one. Rhino does not tell in which order it was selected, so the oldest comes first.
/// </summary>
internal sealed class SelectedBefore(RhinoDoc doc)
{
    private Guid[] ids =
        [.. doc.Objects.GetSelectedObjects(false, false).OrderBy(o => o.RuntimeSerialNumber).Select(o => o.Id)];

    /// <summary>Whether it has curves or surfaces, which <see cref="Take"/> would give.</summary>
    public bool Has(ObjectType filter) => ids.Select(id => doc.Objects.FindId(id)?.Geometry)
        .Any(g => g is not null && (filter == ObjectType.Curve ? g is Curve : Brep.TryConvertBrep(g) is { Faces.Count: 1 }));

    /// <summary>The curves or the surfaces among it.</summary>
    public GeometryBase[] Take(ObjectType filter)
    {
        GeometryBase[] all = [.. ids.Select(id => doc.Objects.FindId(id)?.Geometry).OfType<GeometryBase>()];
        GeometryBase[] wanted = [.. all.Where(g => filter == ObjectType.Curve ? g is Curve : Brep.TryConvertBrep(g) is { Faces.Count: 1 })];
        if (wanted.Length > 0)
        {
            ids = [];
        }
        return wanted;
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
