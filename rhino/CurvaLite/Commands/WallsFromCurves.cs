using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves option of <c>Wall</c>: one wall for each straight piece of the curves that the user picks. The
/// curves stay as they are.
/// </summary>
internal sealed class WallsFromCurves(DocumentModel model, JsonObject settings, SettingsForm? form, PreviewConduit preview)
{
    private static readonly double Shortest = CoreSession.Defaults.GetProperty("shortest_wall").GetDouble();

    private readonly RhinoDoc doc = model.Doc;
    private readonly List<JsonObject> walls = [];
    private int notLevel, curved, tooShort;

    /// <summary>Ask for the curves and make the walls.</summary>
    public void Run()
    {
        if (Pick() is not { Length: > 0 } curves)
        {
            return;
        }
        Read(curves);
        try
        {
            if (walls.Count > 0)
            {
                model.Edit([.. walls]);
            }
            if (Skipped() is { } message)
            {
                RhinoApp.WriteLine(message);
            }
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
        }
        doc.Views.Redraw();
    }

    /// <summary>The curves that the user picks, while the views show their walls.</summary>
    private Curve[] Pick()
    {
        // Curves that were selected before do not count, and have to be free to be picked.
        doc.Objects.UnselectAll();
        using GetObject get = new();
        get.SetCommandPrompt("Select curves for walls");
        get.GeometryFilter = ObjectType.Curve;
        get.SubObjectSelect = false;
        get.EnablePreSelect(false, true);
        void Selected(object? sender, RhinoObjectSelectionEventArgs e) => ShowSelected();
        void SettingChanged(SettingField field, JsonNode? value) => ShowSelected();
        RhinoDoc.SelectObjects += Selected;
        RhinoDoc.DeselectObjects += Selected;
        if (form is not null)
        {
            form.Settings.Changed += SettingChanged;
        }
        try
        {
            get.GetMultiple(1, 0);
            return get.CommandResult() == Rhino.Commands.Result.Success ? [.. get.Objects().Select(o => o.Curve())] : [];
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

    /// <summary>Show the walls of the curves that are selected now.</summary>
    internal void ShowSelected()
    {
        Read(doc.Objects.GetSelectedObjects(false, false).Select(o => o.Geometry).OfType<Curve>());
        preview.Show(walls);
        doc.Views.Redraw();
    }

    /// <summary>Find the walls of these curves, and count what cannot become one.</summary>
    private void Read(IEnumerable<Curve> curves)
    {
        walls.Clear();
        (notLevel, curved, tooShort) = (0, 0, 0);
        foreach (Curve curve in curves)
        {
            BoundingBox box = curve.GetBoundingBox(true);
            if (box.Max.Z - box.Min.Z > doc.ModelAbsoluteTolerance)
            {
                notLevel++;
                continue;
            }
            JsonObject placed = WallCommand.OnPlane(settings, curve.PointAtStart.Z, model.Units);
            AddPieces(curve, placed);
        }
    }

    private void AddPieces(Curve curve, JsonObject placed)
    {
        if (curve.TryGetPolyline(out Polyline points))
        {
            for (int i = 1; i < points.Count; i++)
            {
                AddPiece(points[i - 1], points[i], placed);
            }
        }
        else if (curve is PolyCurve several)
        {
            foreach (Curve piece in several.DuplicateSegments())
            {
                AddPieces(piece, placed);
            }
        }
        else if (curve.IsLinear(doc.ModelAbsoluteTolerance))
        {
            AddPiece(curve.PointAtStart, curve.PointAtEnd, placed);
        }
        else
        {
            curved++;
        }
    }

    private void AddPiece(Point3d start, Point3d end, JsonObject placed)
    {
        (double[] from, double[] to) = (model.Units.Metres(start), model.Units.Metres(end));
        if (double.Hypot(to[0] - from[0], to[1] - from[1]) < Shortest)
        {
            tooShort++;
            return;
        }
        walls.Add(Edits.AddWall(Guid.NewGuid(), from, to, placed));
    }

    /// <summary>How much was skipped and why, or null.</summary>
    private string? Skipped()
    {
        static string Count(int n, string one, string more) => n == 1 ? $"1 {one}" : $"{n} {more}";
        List<string> reasons = [];
        if (notLevel > 0)
        {
            reasons.Add(Count(notLevel, "curve that is not level", "curves that are not level"));
        }
        if (curved > 0)
        {
            reasons.Add(Count(curved, "curved piece, as walls are straight", "curved pieces, as walls are straight"));
        }
        if (tooShort > 0)
        {
            string length = SettingField.ShowLength(Shortest, doc);
            reasons.Add(Count(tooShort, $"piece shorter than {length}", $"pieces shorter than {length}"));
        }
        return reasons.Count == 0 ? null : $"Skipped: {string.Join("; ", reasons)}.";
    }
}