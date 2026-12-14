using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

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
    private readonly Skipped skipped = new();

    /// <summary>Ask for the curves and make the walls.</summary>
    /// <exception cref="CoreException">The walls could not be made.</exception>
    public void Run()
    {
        Curve[] curves = [.. CurvePicking.Pick(doc, "Select curves for walls", ObjectType.Curve, form, preview, ShowSelected).OfType<Curve>()];
        if (curves.Length == 0)
        {
            return;
        }
        Read(curves);
        if (walls.Count > 0)
        {
            model.Edit([.. walls]);
        }
        if (skipped.Message() is { } message)
        {
            RhinoApp.WriteLine(message);
        }
        doc.Views.Redraw();
    }

    /// <summary>Show the walls of the curves that are selected now.</summary>
    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(doc).OfType<Curve>());
        preview.Show(walls);
        doc.Views.Redraw();
    }

    /// <summary>Find the walls of these curves, and count what cannot become one.</summary>
    private void Read(IEnumerable<Curve> curves)
    {
        walls.Clear();
        skipped.Clear();
        foreach (Curve curve in curves)
        {
            if (!CurvePicking.IsLevel(curve, doc))
            {
                skipped.Add("curve that is not level", "curves that are not level");
                continue;
            }
            JsonObject placed = ObjectPrompt.OnPlane(settings, curve.PointAtStart.Z, model.Units);
            foreach (Line? piece in CurvePicking.Pieces(curve, doc.ModelAbsoluteTolerance))
            {
                Add(piece, placed);
            }
        }
    }

    private void Add(Line? piece, JsonObject placed)
    {
        if (piece is not { } line)
        {
            skipped.Add("curved piece, as walls are straight", "curved pieces, as walls are straight");
            return;
        }
        (double[] from, double[] to) = (model.Units.Metres(line.From), model.Units.Metres(line.To));
        if (double.Hypot(to[0] - from[0], to[1] - from[1]) < Shortest)
        {
            string length = SettingField.ShowLength(Shortest, doc);
            skipped.Add($"piece shorter than {length}", $"pieces shorter than {length}");
            return;
        }
        walls.Add(Edits.AddWall(Guid.NewGuid(), from, to, placed));
    }
}
