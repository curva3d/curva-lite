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
            if (kind == ObjectKind.Guide)
            {
                // One guide for each curve, along its shape.
                AddGuide(curve, placed);
                continue;
            }
            // A wall takes each arc of the curve as a curved wall, from its ends through its middle.
            Curve[] segments = curve is PolyCurve poly ? poly.DuplicateSegments() : [curve];
            if (kind == ObjectKind.Wall && segments.Any(IsArcLike))
            {
                foreach (Curve segment in segments)
                {
                    if (segment.IsLinear(doc.ModelAbsoluteTolerance))
                    {
                        Add(new Line(segment.PointAtStart, segment.PointAtEnd), placed);
                    }
                    else if (IsArcLike(segment))
                    {
                        AddArc(segment, placed);
                    }
                    else
                    {
                        foreach (Line? piece in CurvePicking.Pieces(segment, doc.ModelAbsoluteTolerance))
                        {
                            Add(piece, placed);
                        }
                    }
                }
                continue;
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

    /// <summary>A guide for a curve: straight when the curve is, and else with the points of its shape.</summary>
    private void AddGuide(Curve curve, JsonObject placed)
    {
        Point3d[] points = GuidePoints(curve, doc.ModelAbsoluteTolerance);
        if (points.Length < 2 || points.Length > MostGuidePoints)
        {
            skipped.Add("curve that is too long or too short", "curves that are too long or too short");
            return;
        }
        double[][] path = [.. points.Select(model.Units.Metres)];
        AddIfPossible("curve", path.Length == 2
            ? GuideEdits.Add(Guid.NewGuid(), path[0], path[1], LevelStore.Of(doc).List, placed)
            : GuideEdits.Add(Guid.NewGuid(), path, LevelStore.Of(doc).List, placed));
    }

    private const int MostGuidePoints = 4000;

    /// <summary>The points of a curve for a guide: its corners when it has only straight pieces, and else points close enough to look smooth.</summary>
    internal static Point3d[] GuidePoints(Curve curve, double tolerance)
    {
        if (curve.TryGetPolyline(out Polyline corners))
        {
            return [.. corners];
        }
        if (curve is PolyCurve && curve.DuplicateSegments().All(s => s.TryGetPolyline(out _) || s.IsLinear(tolerance)))
        {
            return [.. CurvePicking.Pieces(curve, tolerance).OfType<Line>().Select(l => l.From).Append(curve.PointAtEnd)];
        }
        if (curve.IsLinear(tolerance))
        {
            return [curve.PointAtStart, curve.PointAtEnd];
        }
        PolylineCurve? smooth = curve.ToPolyline(0, 0, 0.05, 0, 0, tolerance, 0, 0, true);
        if (smooth is not null && smooth.PointCount >= 3)
        {
            return [.. Enumerable.Range(0, smooth.PointCount).Select(smooth.Point)];
        }
        return curve.DivideByCount(100, true, out Point3d[] divided) is not null ? divided : [];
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

    /// <summary>A curve that is neither straight nor a polyline: an arc, a circle or a free curve. Those go to the curved walls.</summary>
    private bool IsArcLike(Curve segment) =>
        !segment.IsLinear(doc.ModelAbsoluteTolerance) && !segment.TryGetPolyline(out _);

    /// <summary>
    /// An arc as a curved wall: from its start to its end, and through its middle. A closed curve or one that is not an arc
    /// cannot be one yet, and is skipped with the reason.
    /// </summary>
    private void AddArc(Curve segment, JsonObject placed)
    {
        // A circle is two half-circle walls, joined at their ends, as VisualARQ makes it.
        if (segment.IsClosed && segment.TryGetCircle(out Circle circle, doc.ModelAbsoluteTolerance))
        {
            Point3d[] at = [circle.PointAt(0), circle.PointAt(Math.PI / 2), circle.PointAt(Math.PI), circle.PointAt(3 * Math.PI / 2), circle.PointAt(2 * Math.PI)];
            AddArc(new ArcCurve(new Arc(at[0], at[1], at[2])), placed);
            AddArc(new ArcCurve(new Arc(at[2], at[3], at[4])), placed);
            return;
        }
        if (segment.IsClosed || !segment.TryGetArc(out Arc _, doc.ModelAbsoluteTolerance))
        {
            skipped.Add("free curve (curved walls take arcs and circles for now)", "free curves (curved walls take arcs and circles for now)");
            return;
        }
        if (segment.GetLength() / model.Units.Scale < Shortest)
        {
            string length = SettingField.ShowLength(Shortest, doc);
            skipped.Add($"piece shorter than {length}", $"pieces shorter than {length}");
            return;
        }
        Guid id = Guid.NewGuid();
        JsonObject wall = Edits.AddWall(id, model.Units.Metres(segment.PointAtStart), model.Units.Metres(segment.PointAtEnd), placed);
        JsonObject curve = Edits.CurveWall(id, model.Units.Metres(segment.PointAtNormalizedLength(0.5)));
        try
        {
            model.Core.Preview([wall, curve]);
            made.Add(wall);
            made.Add(curve);
        }
        catch (CoreException e)
        {
            string why = e.Message.TrimEnd('.');
            skipped.Add($"arc ({why})", $"arcs ({why})");
        }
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
