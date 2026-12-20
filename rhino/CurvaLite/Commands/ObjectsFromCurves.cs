using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves option of <c>Wall</c>, <c>CurtainWall</c>, <c>Beam</c>, <c>Railing</c> and <c>Guide</c>: one object for
/// each straight piece of the curves that the user picks, or one railing for each curve. The curves stay as they are.
/// </summary>
internal sealed class ObjectsFromCurves(
    DocumentModel model, ObjectKind kind, JsonObject settings, SelectedBefore before, InsertWindow? form, PreviewConduit preview)
{
    public ObjectsFromCurves(ObjectPrompt ask, ObjectKind kind)
        : this(ask.Model, kind, ask.Settings, ask.Before, ask.Form, ask.Preview)
    {
    }

    private static readonly double Shortest = CoreSession.Defaults.GetProperty("shortest_wall").GetDouble();

    private readonly RhinoDoc doc = model.Doc;
    private readonly List<JsonObject> made = [];
    private readonly Skipped skipped = new();
    private readonly string names = HomeLayers.Name(kind).ToLowerInvariant();

    /// <summary>Make objects from curves, again and again until the user gives none.</summary>
    /// <exception cref="CoreException">They could not be made.</exception>
    public void RunUntilDone()
    {
        while (Run())
        {
        }
    }

    /// <summary>Ask for the curves and make the objects.</summary>
    /// <returns>Whether there were any curves.</returns>
    private bool Run()
    {
        Curve[] curves = [.. CurvePicking.Pick(doc, $"Select curves for {names}", ObjectType.Curve, before, form, preview, ShowSelected).OfType<Curve>()];
        if (curves.Length == 0)
        {
            return false;
        }
        Read(curves);
        if (kind == ObjectKind.Guide && made.Count > 0)
        {
            NameGuides();
        }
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
            if (kind == ObjectKind.Railing)
            {
                AddRailing(curve);
                continue;
            }
            bool isWall = kind is ObjectKind.Wall or ObjectKind.CurtainWall or ObjectKind.Guide;
            if (isWall && !CurvePicking.IsLevel(curve, doc))
            {
                skipped.Add("curve that is not level", "curves that are not level");
                continue;
            }
            JsonObject placed = isWall ? ObjectPrompt.OnPlane(settings, curve.PointAtStart.Z, model.Units) : settings;
            if (kind == ObjectKind.Guide)
            {
                // Each one gets the next free label.
                placed = GuideCommand.Placed(settings, curve.PointAtStart.Z, model.Units);
                placed["name"] = "";
            }
            foreach (Line? piece in CurvePicking.Pieces(curve, doc.ModelAbsoluteTolerance))
            {
                Add(piece, placed);
            }
        }
    }

    /// <summary>
    /// Ask for the label of the first guide, as VisualARQ does. The next free one is offered, and the others count on from it.
    /// </summary>
    private void NameGuides()
    {
        string offered = model.Core.GuideLabel(null);
        using Rhino.Input.Custom.GetString get = new();
        get.SetCommandPrompt("Label of the first guide");
        get.SetDefaultString(offered);
        get.AcceptNothing(true);
        Rhino.Input.GetResult result = get.GetLiteralString();
        if (result == Rhino.Input.GetResult.Cancel)
        {
            made.Clear();
            return;
        }
        string label = result == Rhino.Input.GetResult.String && get.StringResult().Trim() is { Length: > 0 } typed ? typed : offered;
        foreach (JsonObject guide in made)
        {
            guide["settings"]!["name"] = label;
            label = model.Core.GuideLabel(label);
        }
    }

    private void AddRailing(Curve curve)
    {
        if (curve.IsClosed)
        {
            skipped.Add("closed curve, as a railing has two ends", "closed curves, as railings have two ends");
            return;
        }
        Line?[] pieces = [.. CurvePicking.Pieces(curve, doc.ModelAbsoluteTolerance)];
        if (pieces.Length == 0 || pieces.Contains(null))
        {
            skipped.Add($"curve that is not straight, as {names} are", $"curves that are not straight, as {names} are");
            return;
        }
        Line[] lines = [.. pieces.OfType<Line>()];
        AddIfPossible("curve", Edits.AddRailing(
            Guid.NewGuid(), lines.Select(l => l.To).Prepend(lines[0].From).Select(model.Units.Metres), settings));
    }

    /// <summary>One curve or piece that cannot become an object must not keep the others from getting theirs.</summary>
    private void AddIfPossible(string of, JsonObject edit)
    {
        try
        {
            model.Core.Preview([edit]);
            made.Add(edit);
        }
        catch (CoreException e)
        {
            string why = e.Message.TrimEnd('.');
            skipped.Add($"{of} ({why})", $"{of}s ({why})");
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
        if (kind == ObjectKind.CurtainWall)
        {
            AddIfPossible("piece", Edits.AddWall(Guid.NewGuid(), from, to, placed, kind));
            return;
        }
        if (kind == ObjectKind.Guide)
        {
            AddIfPossible("piece", GuideEdits.Add(Guid.NewGuid(), from, to, LevelStore.Of(doc).List, placed));
            return;
        }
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
