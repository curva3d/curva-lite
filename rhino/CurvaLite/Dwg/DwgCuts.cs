using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Dwg;

/// <summary>
/// What a cut plane of a detail makes of the objects it cuts: the outline of each cut face, a hatch inside it, the lines between
/// the layers of a wall, and in a floor plan the lines of doors and stairs. The same work as the cut views and the plan
/// drawings do; the cut faces come from <see cref="CutFaces"/>, and the lines from <see cref="PlanLines"/>.
/// </summary>
internal static class DwgCuts
{
    /// <summary>The flat pieces of all cuts of a detail. Only a parallel detail can be cut: a perspective one has no flat plane.</summary>
    /// <param name="doc">The model.</param>
    /// <param name="view">The view of the detail.</param>
    /// <param name="items">What the detail shows.</param>
    /// <param name="pieces">The heights and the live section that the view shows.</param>
    /// <param name="toFlat">Where the view puts a point of the model, flat.</param>
    /// <param name="window">The edge of the detail in the flat plane.</param>
    internal static List<DwgPiece> Of(RhinoDoc doc, RhinoViewport view, RhinoObject[] items, Piece[] pieces, Transform toFlat, BoundingBox window)
    {
        double tolerance = doc.ModelAbsoluteTolerance;
        double unit = Units.Of(doc).Scale;
        LevelPlace? level = LevelViews.IsPlan(view) ? LevelViews.Cut(doc, view) : null;
        List<DwgPiece> found = [];
        foreach (Limit limit in pieces.SelectMany(p => p.Limits).Distinct())
        {
            // A plan shows the cut of a stair as a line across it, so it is not filled.
            bool isPlanCut = level is not null && limit.Keeps.Z < 0 && Math.Abs(limit.Place + (level.CutZ * unit)) <= tolerance;
            IEnumerable<RhinoObject> cut = isPlanCut ? items.Where(i => ObjectRecord.Read(i)?.Kind != ObjectKind.Stair) : items;
            foreach ((RhinoObject item, CutFace face) in CutFaces.Of(cut, limit, isPlan: LevelViews.IsPlan(view)))
            {
                found.AddRange(Face(item, face, toFlat, window, tolerance));
            }
        }
        if (level is not null)
        {
            found.AddRange(PlanSymbols(doc, level, items, toFlat, window, tolerance));
        }
        return found;
    }

    private static IEnumerable<DwgPiece> Face(RhinoObject item, CutFace face, Transform toFlat, BoundingBox window, double tolerance)
    {
        List<DwgPiece> made = [];
        List<Curve> loops = [];
        foreach (Polyline outline in face.Outlines)
        {
            Polyline flat = Flat(outline, toFlat);
            foreach (Curve piece in DwgClip.Curve(new PolylineCurve(flat), window, tolerance))
            {
                made.Add(new DwgPiece(piece, item.Attributes));
            }
            // A face seen edge on has no area. Its outline is all there is of it.
            if (Math.Abs(Area(flat)) > tolerance * tolerance && DwgClip.Polygon(flat, window) is { } inside)
            {
                loops.Add(new PolylineCurve(inside));
            }
        }
        foreach (Line layer in face.Layers)
        {
            Polyline flat = Flat(new Polyline([layer.From, layer.To]), toFlat);
            made.AddRange(DwgClip.Curve(new PolylineCurve(flat), window, tolerance).Select(c => new DwgPiece(c, item.Attributes)));
        }
        foreach (Hatch fill in loops.Count > 0 ? Hatch.Create(loops, 0, 0, 1, tolerance) ?? [] : [])
        {
            made.Add(new DwgPiece(fill, item.Attributes, null, true));
        }
        return made;
    }

    /// <summary>The swing of doors and the arrows of stairs, and the dashed lines of beams and stairs above the cut.</summary>
    private static IEnumerable<DwgPiece> PlanSymbols(RhinoDoc doc, LevelPlace level, RhinoObject[] items, Transform toFlat, BoundingBox window, double tolerance)
    {
        DocumentModel? model = Models.Find(doc);
        if (model is null)
        {
            yield break;
        }
        PlanLines lines = new();
        lines.Find(model, level);
        HashSet<Guid> shown = [.. items.Select(i => i.Id)];
        foreach ((Guid id, Point3d[][] own) in lines.Cut.Where(l => shown.Contains(l.Key)))
        {
            foreach (DwgPiece piece in Pieces(model.Block(id), own, null))
            {
                yield return piece;
            }
        }
        // The arcs between the layers of a curved wall stay arcs in the drawing.
        foreach ((Guid id, Point3d[][] arcs) in lines.CutArcs.Where(l => shown.Contains(l.Key)))
        {
            foreach (DwgPiece piece in ArcPieces(model.Block(id), arcs))
            {
                yield return piece;
            }
        }
        foreach ((Guid id, Point3d[][] own) in lines.Above)
        {
            string dashes = model.Get(id)?.Kind == ObjectKind.Stair ? "Dashed" : "DashDot";
            foreach (DwgPiece piece in Pieces(model.Block(id), own, dashes))
            {
                yield return piece;
            }
        }

        IEnumerable<DwgPiece> Pieces(RhinoObject? item, Point3d[][] polylines, string? dashes) => item is null ? [] : polylines
            .SelectMany(l => DwgClip.Curve(new PolylineCurve(Flat(new Polyline(l), toFlat)), window, tolerance))
            .Select(c => new DwgPiece(c, item.Attributes, dashes));

        IEnumerable<DwgPiece> ArcPieces(RhinoObject? item, Point3d[][] arcs) => item is null ? [] : arcs
            .Where(a => a.Length == 3)
            .SelectMany(a => DwgClip.Curve(FlatArc(a), window, tolerance))
            .Select(c => new DwgPiece(c, item.Attributes, null));

        // An arc through three points, as the view puts it, in the flat plane.
        ArcCurve FlatArc(Point3d[] three)
        {
            Point3d[] flat = [.. three.Select(p => { Point3d q = p; q.Transform(toFlat); return new Point3d(q.X, q.Y, 0); })];
            return new ArcCurve(new Arc(flat[0], flat[1], flat[2]));
        }
    }

    /// <summary>A polyline as the view puts it, in the flat plane.</summary>
    internal static Polyline Flat(Polyline line, Transform toFlat)
    {
        Polyline copy = new(line);
        copy.Transform(toFlat);
        for (int i = 0; i < copy.Count; i++)
        {
            copy[i] = new Point3d(copy[i].X, copy[i].Y, 0);
        }
        return copy;
    }

    /// <summary>The area of a closed flat outline, negative when it runs clockwise.</summary>
    private static double Area(Polyline outline)
    {
        double sum = 0;
        for (int i = 0; i + 1 < outline.Count; i++)
        {
            sum += (outline[i].X * outline[i + 1].Y) - (outline[i + 1].X * outline[i].Y);
        }
        return sum / 2;
    }
}
