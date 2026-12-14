using CurvaLite.Core;
using CurvaLite.Display;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>The outline of a solid that is cut, flat in the drawing.</summary>
internal sealed record CutShape(Guid Item, Curve[] Loops);

/// <summary>Leaves out the lines of a drawing that are only there because two walls or beams of the same style join.</summary>
internal sealed class WallJoints(Joint[] joints, double unit)
{
    private readonly ILookup<Guid, (Guid Other, double Near)> joined = Joints.ByObject(joints, unit);
    private readonly Dictionary<Guid, List<(Line Seam, double Near)>> seams = [];

    /// <summary>Make one shape of the walls that join each other. The others stay as they are.</summary>
    public List<CutShape> Unite(List<CutShape> shapes)
    {
        // A wall that another one crosses has two solids.
        Dictionary<Guid, CutShape> walls = shapes.Where(s => joined.Contains(s.Item) && s.Loops.Length > 0).GroupBy(s => s.Item)
            .ToDictionary(g => g.Key, g => new CutShape(g.Key, [.. g.SelectMany(s => s.Loops)]));
        List<CutShape> all = [.. shapes.Where(s => !walls.ContainsKey(s.Item))];
        while (walls.Count > 0)
        {
            List<CutShape> group = [walls.Values.First()];
            walls.Remove(group[0].Item);
            for (int i = 0; i < group.Count; i++)
            {
                foreach ((Guid other, _) in joined[group[i].Item])
                {
                    if (walls.Remove(other, out CutShape? found))
                    {
                        group.Add(found);
                    }
                }
            }
            all.AddRange(United(group) is { } one ? [one] : group);
        }
        return all;
    }

    /// <summary>
    /// Find the edges that two walls share where the face of the one goes on in the face of the other: the tops of walls
    /// in a plan, and sides in a section. Only faces that can be seen count: those that look up.
    /// </summary>
    public void FindSeams(IEnumerable<(Guid Item, GeometryBase Solid)> solids)
    {
        Dictionary<Guid, Side[]> sides = solids.Where(s => joined.Contains(s.Item)).GroupBy(s => s.Item)
            .ToDictionary(g => g.Key, g => g.Select(s => s.Solid).OfType<Brep>().SelectMany(Sides).ToArray());
        foreach ((Guid id, Side[] own) in sides)
        {
            List<(Line, double)> found = seams[id] = [];
            foreach ((Guid other, double near) in joined[id])
            {
                foreach ((Side a, Side b) in own.SelectMany(a => sides.GetValueOrDefault(other, []).Select(b => (a, b))).Where(p => p.a.GoesOnIn(p.b, near)))
                {
                    found.AddRange(Joints.Shared(a.Edges, b.Edges, near).Select(l => (Flat(l), near)));
                }
            }
        }
    }

    /// <summary>What stays of a line of the drawing that is an edge of this object.</summary>
    public IEnumerable<Curve> WithoutSeams(Guid? item, Curve edge)
    {
        if (item is not { } id || !seams.TryGetValue(id, out List<(Line Seam, double Near)>? own) || own.Count == 0 || !edge.IsLinear())
        {
            return [edge];
        }
        Line whole = new(edge.PointAtStart, edge.PointAtEnd);
        List<Line> left = [whole];
        foreach ((Line seam, double near) in own)
        {
            Line opposite = seam.Direction * whole.Direction > 0 ? new Line(seam.To, seam.From) : seam;
            left = Joints.Without(left, [opposite], near);
        }
        return left is [var all] && all == whole ? [edge] : left.Select(l => new LineCurve(l));
    }

    /// <summary>The walls as one shape, or null when their edges do not make closed outlines.</summary>
    private CutShape? United(List<CutShape> group)
    {
        Dictionary<Guid, Line[]> edges = [];
        foreach (CutShape wall in group)
        {
            Polyline[] loops = [.. wall.Loops.Select(l => l.TryGetPolyline(out Polyline line) ? line : null).OfType<Polyline>()];
            if (loops.Length < wall.Loops.Length)
            {
                return null;
            }
            edges[wall.Item] = [.. Joints.Directed(loops, Plane.WorldXY).SelectMany(l => l.GetSegments())];
        }
        List<Curve> left = [];
        double gap = 0;
        foreach ((Guid id, Line[] own) in edges)
        {
            IEnumerable<Line> open = own;
            foreach ((Guid other, double near) in joined[id].Where(j => edges.ContainsKey(j.Other)))
            {
                open = Joints.Without(open, edges[other], near);
                gap = Math.Max(gap, near);
            }
            left.AddRange(open.Select(l => new LineCurve(l)));
        }
        Curve[] outlines = Curve.JoinCurves(left, gap * 2);
        return outlines.Length > 0 && outlines.All(o => o.IsClosed) ? new CutShape(group[0].Item, [.. outlines.Select(o => Simple(o, gap))]) : null;
    }

    /// <summary>The same outline without corners where it goes straight on.</summary>
    private static Curve Simple(Curve outline, double near)
    {
        if (!outline.TryGetPolyline(out Polyline line))
        {
            return outline;
        }
        line.MergeColinearSegments(1e-3, true);
        line.DeleteShortSegments(near);
        return line.IsClosed && line.Count > 3 ? new PolylineCurve(line) : outline;
    }

    private static Line Flat(Line line) => new(line.FromX, line.FromY, 0, line.ToX, line.ToY, 0);

    private static IEnumerable<Side> Sides(Brep solid)
    {
        foreach (BrepFace face in solid.Faces)
        {
            if (!face.TryGetPlane(out Plane plane))
            {
                continue;
            }
            // It points out of the solid: for a face, Rhino has already turned it around where that is needed.
            Vector3d outwards = face.NormalAt(face.Domain(0).Mid, face.Domain(1).Mid);
            Polyline[] loops = [.. face.Loops.Select(l => l.To3dCurve().TryGetPolyline(out Polyline line) ? line : null).OfType<Polyline>()];
            if (outwards.Z > 0.01 && loops.Length == face.Loops.Count)
            {
                Plane seen = new(plane.Origin, outwards);
                yield return new Side(seen, [.. Joints.Directed(loops, seen).SelectMany(l => l.GetSegments())]);
            }
        }
    }

    /// <summary>A flat side of a wall, with what it looks to, and its edges with the side on their left.</summary>
    private sealed record Side(Plane Plane, Line[] Edges)
    {
        public bool GoesOnIn(Side other, double near) => Plane.ZAxis.IsParallelTo(other.Plane.ZAxis, 1e-3) == 1
            && other.Edges.Any(e => Math.Abs(Plane.DistanceTo(e.From)) <= near);
    }
}
