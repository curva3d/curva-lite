using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves option of <c>Wall</c> and <c>Beam</c>: one object for each straight piece of the curves that the user
/// picks. The curves stay as they are.
/// </summary>
internal sealed class ObjectsFromCurves(
    DocumentModel model, ObjectKind kind, JsonObject settings, SettingsForm? form, PreviewConduit preview)
{
    private static readonly double Shortest = CoreSession.Defaults.GetProperty("shortest_wall").GetDouble();

    private readonly RhinoDoc doc = model.Doc;
    private readonly List<JsonObject> made = [];
    private readonly Skipped skipped = new();
    private readonly string names = HomeLayers.Name(kind).ToLowerInvariant();

    /// <summary>Ask for the curves and make the objects.</summary>
    /// <exception cref="CoreException">They could not be made.</exception>
    public void Run()
    {
        Curve[] curves = [.. CurvePicking.Pick(doc, $"Select curves for {names}", ObjectType.Curve, form, preview, ShowSelected).OfType<Curve>()];
        if (curves.Length == 0)
        {
            return;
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
    }

    /// <summary>Show the objects of the curves that are selected now.</summary>
    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(doc).OfType<Curve>());
        preview.Show(made);
        doc.Views.Redraw();
    }

    /// <summary>Find the objects for these curves, and count what cannot become one. A beam can slope.</summary>
    private void Read(IEnumerable<Curve> curves)
    {
        made.Clear();
        skipped.Clear();
        foreach (Curve curve in curves)
        {
            if (kind == ObjectKind.Wall && !CurvePicking.IsLevel(curve, doc))
            {
                skipped.Add("curve that is not level", "curves that are not level");
                continue;
            }
            JsonObject placed = kind == ObjectKind.Wall ? ObjectPrompt.OnPlane(settings, curve.PointAtStart.Z, model.Units) : settings;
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
            skipped.Add($"curved piece, as {names} are straight", $"curved pieces, as {names} are straight");
            return;
        }
        (double[] from, double[] to) = (model.Units.Metres(line.From), model.Units.Metres(line.To));
        if (line.Length / model.Units.Scale < Shortest)
        {
            string length = SettingField.ShowLength(Shortest, doc);
            skipped.Add($"piece shorter than {length}", $"pieces shorter than {length}");
            return;
        }
        made.Add(kind == ObjectKind.Wall ? Edits.AddWall(Guid.NewGuid(), from, to, placed)
            : Edits.AddMember(kind, Guid.NewGuid(), from, to, placed));
    }
}
