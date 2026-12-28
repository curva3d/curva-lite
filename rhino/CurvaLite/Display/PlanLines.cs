using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// What a floor plan shows besides solids: the lines between the layers of walls, the swing of doors, the arrow and the
/// step numbers of stairs, and the lines of what is above the cut. The core is asked again when the model or the cut is another one than last time.
/// </summary>
internal sealed class PlanLines
{
    private (DocumentModel? Model, int Revision, double Z, double? Top) last;

    /// <summary>The lines of each object that is cut.</summary>
    public Dictionary<Guid, Point3d[][]> Cut { get; private set; } = [];

    /// <summary>The arcs of each curved object that is cut, each as its start, a point on it and its end.</summary>
    public Dictionary<Guid, Point3d[][]> CutArcs { get; private set; } = [];

    /// <summary>The lines and arcs of a cut object, the arcs as points along them, for the screen.</summary>
    public Point3d[][] Drawn(Guid id) => [.. Cut.GetValueOrDefault(id, []), .. CutArcs.GetValueOrDefault(id, []).Select(Sampled)];

    /// <summary>An arc through three points, as points along it.</summary>
    internal static Point3d[] Sampled(Point3d[] three)
    {
        if (three.Length != 3)
        {
            return three;
        }
        using ArcCurve arc = new(new Arc(three[0], three[1], three[2]));
        return arc.DivideByCount(48, true) is { } at ? [.. at.Select(t => arc.PointAt(t))] : three;
    }

    /// <summary>The step numbers of each stair that is cut.</summary>
    public Dictionary<Guid, Text3d[]> Texts { get; private set; } = [];

    /// <summary>The lines above the cut, of each object that shows there.</summary>
    public Dictionary<Guid, Point3d[][]> Above { get; private set; } = [];

    /// <summary>What is cut at a height of its own.</summary>
    public PlacedCut[] Own { get; private set; } = [];

    /// <summary>The holes that those make in walls.</summary>
    public Dictionary<Guid, PlanHoles> Holes { get; private set; } = [];

    /// <summary>The lines of everything that shows although it is wholly above the cut.</summary>
    public IEnumerable<(Guid Id, Point3d[][] Lines)> AllAbove(LevelPlace level) =>
        Above.Select(a => (a.Key, a.Value)).Concat(Own.Where(o => o.Low >= level.CutZ).Select(o => (o.Id, o.Lines)));

    public void Find(DocumentModel? model, LevelPlace level)
    {
        // What belongs to the next level is not shown.
        double? top = level.Height is { } height ? level.Z + height : null;
        (DocumentModel?, int, double, double?) wanted = (model, model?.Revision ?? 0, level.CutZ, top);
        if (wanted == last)
        {
            return;
        }
        last = wanted;
        (Cut, Texts, Above, Own, Holes) = ([], [], [], [], []);
        CutArcs = [];
        if (model is not null)
        {
            Units units = model.Units;
            CutLines[] cut = model.Core.CutLines(level.CutZ, level.Z, top);
            Cut = cut.ToDictionary(c => c.Id, c => units.Lines(units.Place(c.Frame), c.Lines));
            CutArcs = cut.Where(c => c.Arcs.Length > 0).ToDictionary(c => c.Id, c => units.Lines(units.Place(c.Frame), c.Arcs));
            Texts = cut.Where(c => c.Texts.Length > 0).ToDictionary(c => c.Id, c => c.Texts.Select(t => Text(t, units)).ToArray());
            Above = model.Core.Overhead(level.CutZ, top).ToDictionary(b => b.Id, b => units.Lines(Transform.Identity, b.Lines));
            Own = [.. model.Core.OwnCuts(level.CutZ, level.Z, top).Select(c => PlacedCut.Of(c, units))];
            Holes = PlanHoles.Of(Own);
        }
    }

    /// <summary>Whether a floor plan shows an object although all of it is above the cut.</summary>
    public bool HasAbove(RhinoDoc doc, RhinoViewport view, Guid id)
    {
        if (!LevelViews.IsPlan(view) || LevelViews.Cut(doc, view) is not { } level)
        {
            return false;
        }
        Find(Models.Find(doc), level);
        return AllAbove(level).Any(a => a.Id == id);
    }

    private static Text3d Text(PlanText text, Units units) =>
        new(text.Text, new Plane(units.Point(text.At), Vector3d.ZAxis), text.Height * units.Scale)
        {
            FontFace = "Arial",
            HorizontalAlignment = TextHorizontalAlignment.Center,
            VerticalAlignment = TextVerticalAlignment.Middle,
        };
}
