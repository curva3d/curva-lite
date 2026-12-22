using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Where walls of the same style join, no line is drawn between them. The core says which walls those are. Here the edges
/// are found that two of them share, and left out.
/// </summary>
internal static class Joints
{
    /// <summary>How far in front of the cut something must be to cover what lies in it, in metres.</summary>
    private const double InFront = 0.001;

    /// <summary>The joints of each object.</summary>
    public static ILookup<Guid, (Guid Other, double Near)> ByObject(IEnumerable<Joint> joints, double unit) => joints
        .SelectMany(j => new[] { (Own: j.Walls[0], Other: j.Walls[1], j.Near), (Own: j.Walls[1], Other: j.Walls[0], j.Near) })
        .ToLookup(j => j.Own, j => (j.Other, j.Near * unit));

    /// <summary>
    /// The parts of edges that do not run along an edge of the other shape, which is on the other side of it. Edges have
    /// their own shape on the left, so there they run in opposite directions.
    /// </summary>
    /// <param name="edges">The edges.</param>
    /// <param name="others">Those of the other shape.</param>
    /// <param name="near">How far apart the same edge can be.</param>
    public static List<Line> Without(IEnumerable<Line> edges, IReadOnlyCollection<Line> others, double near) =>
        Split(edges, others, near, false);

    /// <summary>The parts that two shapes share.</summary>
    public static List<Line> Shared(IEnumerable<Line> edges, IReadOnlyCollection<Line> others, double near) =>
        Split(edges, others, near, true);

    /// <summary>
    /// The outline of a cut face without the lines to the walls that it joins, as far as a view shows those, and these
    /// lines, a little in front of the cut.
    /// </summary>
    public static (Line[] Outline, Line[] Between) Open(RhinoObject item, CutFace face, Limit limit, RhinoViewport view)
    {
        List<Line> edges = [.. face.Edges], between = [];
        if (Models.Find(item.Document) is not { } model)
        {
            return ([.. edges], []);
        }
        foreach ((Guid id, double near) in model.Joints[item.Id])
        {
            if (model.Block(id) is { } other && IsVisible(other, view) && CutFaces.Of([other], limit, isPlan: LevelViews.IsPlan(view)) is [var found])
            {
                Line[] others = [.. found.Face.Edges];
                between.AddRange(Shared(edges, others, near));
                edges = Without(edges, others, near);
            }
        }
        return ([.. edges], InFrontOf(limit, between, Units.Of(item.Document)));
    }

    /// <summary>Lines in a cut, moved a little towards who looks at it, so that its fill does not hide them.</summary>
    public static Line[] InFrontOf(Limit limit, IEnumerable<Line> lines, Units units)
    {
        Transform forwards = Forwards(limit, units);
        return [.. lines.Select(l => new Line(forwards * l.From, forwards * l.To))];
    }

    /// <summary>The move a little towards who looks at a cut.</summary>
    public static Transform Forwards(Limit limit, Units units) => Transform.Translation(-limit.Keeps * InFront * units.Scale);

    /// <summary>
    /// Give loops the direction that has the shape on their left: the outer ones anticlockwise and holes clockwise, as the
    /// normal of the plane sees them.
    /// </summary>
    public static Polyline[] Directed(Polyline[] loops, Plane plane)
    {
        Polyline[] flat = [.. loops.Select(l => new Polyline(l.Select(p => Flat(p, plane))))];
        for (int i = 0; i < loops.Length; i++)
        {
            Point3d on = flat[i].SegmentAt(0).PointAt(0.5);
            bool isHole = flat.Where((l, other) => other != i && IsInside(on, l)).Count() % 2 == 1;
            if (Area(flat[i]) > 0 == isHole)
            {
                loops[i].Reverse();
            }
        }
        return loops;
    }

    /// <summary>Whether an object is not hidden, by itself, by its layer or by a preview in its place.</summary>
    public static bool IsVisible(RhinoObject item, RhinoViewport view) =>
        !item.IsHidden && item.Attributes.Visible && !PreviewConduit.Hides(item.Id)
        && item.Document.Layers.FindIndex(item.Attributes.LayerIndex) is { IsVisible: true } layer && layer.PerViewportIsVisible(view.Id);

    private static List<Line> Split(IEnumerable<Line> edges, IReadOnlyCollection<Line> others, double near, bool shared)
    {
        List<Line> found = [];
        foreach (Line edge in edges)
        {
            double length = edge.Length;
            double at = 0;
            foreach ((double from, double to) in others.Select(o => Overlap(edge, length, o, near)).Where(o => o.To - o.From > near).Order())
            {
                if (shared)
                {
                    Add(Math.Max(at, from), to);
                }
                else
                {
                    Add(at, from);
                }
                at = Math.Max(at, to);
            }
            if (!shared)
            {
                Add(at, length);
            }

            void Add(double from, double to)
            {
                if (to - from > near)
                {
                    found.Add(new Line(edge.PointAt(from / length), edge.PointAt(to / length)));
                }
            }
        }
        return found;
    }

    /// <summary>Which part of an edge another one runs along in the opposite direction, as distances from its start.</summary>
    private static (double From, double To) Overlap(Line edge, double length, Line other, double near)
    {
        Vector3d way = edge.Direction / length;
        (double from, double to) = (way * (other.To - edge.From), way * (other.From - edge.From));
        (double start, double end) = (Math.Max(0, from), Math.Min(length, to));
        if (end - start <= near)
        {
            return (0, 0);
        }
        bool IsNear(double at) => (edge.From + (way * at)).DistanceTo(other.PointAt((to - at) / (to - from))) <= near;
        return IsNear(start) && IsNear(end) ? (start, end) : (0, 0);
    }

    private static Point3d Flat(Point3d p, Plane plane) => plane.RemapToPlaneSpace(p, out Point3d flat) ? flat : p;

    private static double Area(Polyline loop) => loop.GetSegments().Sum(s => (s.FromX * s.ToY) - (s.ToX * s.FromY)) / 2;

    private static bool IsInside(Point3d p, Polyline loop) => loop.GetSegments().Count(s =>
        s.FromY > p.Y != s.ToY > p.Y && p.X < s.FromX + ((p.Y - s.FromY) / (s.ToY - s.FromY) * (s.ToX - s.FromX))) % 2 == 1;
}
