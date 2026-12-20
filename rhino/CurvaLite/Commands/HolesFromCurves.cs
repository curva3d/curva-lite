using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves option of <c>Door</c>, <c>Window</c> and <c>Opening</c>: one for each closed, flat curve with straight
/// sides that the user picks, at the place of the curve. The curves stay as they are.
/// </summary>
internal sealed class HolesFromCurves(
    DocumentModel model, ObjectKind kind, JsonObject settings, SelectedBefore before, InsertWindow? form, PreviewConduit preview)
{
    public HolesFromCurves(ObjectPrompt ask, ObjectKind kind)
        : this(ask.Model, kind, ask.Settings, ask.Before, ask.Form, ask.Preview)
    {
    }

    private readonly RhinoDoc doc = model.Doc;
    private readonly List<JsonObject> made = [];
    private readonly Skipped skipped = new();
    private readonly string names = kind.Words().ToLowerInvariant() + "s";

    /// <summary>Ask for the curves and make the objects.</summary>
    /// <returns>Whether there were any curves.</returns>
    public bool Run()
    {
        Curve[] curves = [.. CurvePicking.Pick(doc, $"Select curves for {names}", ObjectType.Curve, before, form, preview, ShowSelected).OfType<Curve>()];
        if (curves.Length == 0)
        {
            return false;
        }
        Read(curves);
        if (made.Count > 0)
        {
            model.Edit([.. made]);
        }
        if (skipped.Message() is { } message)
        {
            RhinoApp.WriteLine(message);
        }
        doc.Views.Redraw();
        return true;
    }

    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(doc).OfType<Curve>());
        preview.Show(made);
        doc.Views.Redraw();
    }

    /// <summary>The corners of a closed curve with straight sides, or null with the reason in <paramref name="skipped"/>.</summary>
    internal static double[][]? Corners(Curve curve, double tolerance, Units units, Skipped skipped, string names)
    {
        if (!curve.IsClosed)
        {
            skipped.Add($"curve that is not closed", "curves that are not closed");
            return null;
        }
        Line?[] pieces = [.. CurvePicking.Pieces(curve, tolerance)];
        if (pieces.Length < 3 || pieces.Contains(null))
        {
            // Arcs wait for OPO: library issue 153.
            skipped.Add($"curve with curved sides, which {names} cannot have yet", $"curves with curved sides, which {names} cannot have yet");
            return null;
        }
        return [.. pieces.OfType<Line>().Select(l => units.Metres(l.From))];
    }

    private void Read(IEnumerable<Curve> curves)
    {
        made.Clear();
        skipped.Clear();
        foreach (Curve curve in curves)
        {
            if (Corners(curve, doc.ModelAbsoluteTolerance, model.Units, skipped, names) is not { } corners)
            {
                continue;
            }
            JsonObject edit = ShapeEdits.AddFromCurve(kind, Guid.NewGuid(), corners, settings, SeenSpace.Walls(doc));
            try
            {
                model.Core.Preview([edit]);
                made.Add(edit);
            }
            catch (CoreException e)
            {
                string why = e.Message.TrimEnd('.');
                skipped.Add($"curve ({why})", $"curves ({why})");
            }
        }
    }
}
