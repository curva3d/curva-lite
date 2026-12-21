using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Display;

/// <summary>
/// The columns that a plan cuts. The lines of a wall inside such a column are left out, as the column goes through it. What
/// is inside a hollow column is too.
/// </summary>
/// <param name="outlines">The closed outlines of the cut columns, at height zero.</param>
/// <param name="tolerance">How exactly lines are cut.</param>
internal sealed class ColumnCover(IEnumerable<Curve> outlines, double tolerance)
{
    public static readonly ColumnCover None = new([], 1);

    /// <summary>Where a piece is tested, as parts of its length.</summary>
    private static readonly double[] Samples = [0.25, 0.5, 0.75];

    /// <summary>How much further from an outline a point counts as on it, as a multiple of the tolerance.</summary>
    private const double Loose = 10;

    /// <summary>The largest angle between an outline and a piece that runs along it, in radians.</summary>
    private const double Along = 0.35;

    /// <summary>Into how many parts a bent piece is tried.</summary>
    private const int ChunkCount = 24;

    /// <summary>How often a bent piece that is only partly covered is halved.</summary>
    private const int MaxDepth = 8;

    private readonly (Curve Outline, BoundingBox Box)[] all = [.. outlines.Select(o => (o, Wider(o.GetBoundingBox(true), tolerance)))];

    /// <summary>The columns that a floor plan cuts and shows.</summary>
    public static ColumnCover In(RhinoViewport view, DocumentModel? model, Limit cut, Func<RhinoObject, bool> isShown)
    {
        RhinoObject[] columns = [.. model?.Objects.Values.Where(o => o.Kind == ObjectKind.Column).Select(o => model.Block(o.Record.Id))
            .OfType<RhinoObject>().Where(o => Joints.IsVisible(o, view) && isShown(o)) ?? []];
        return columns.Length == 0 ? None : new(
            CutFaces.Of(columns, cut).SelectMany(f => f.Face.Outlines).Select(o => new PolylineCurve(o.Select(p => new Point3d(p.X, p.Y, 0)))),
            model!.Doc.ModelAbsoluteTolerance);
    }

    /// <summary>The pieces of a curve, cut where it meets others.</summary>
    public static Curve[] Pieces(Curve line, IEnumerable<Curve> others, double tolerance)
    {
        double[] cuts = [.. others.SelectMany(o => Intersection.CurveCurve(line, o, tolerance, tolerance) ?? Enumerable.Empty<IntersectionEvent>())
            .SelectMany(e => e.IsOverlap ? new[] { e.OverlapA.T0, e.OverlapA.T1 } : [e.ParameterA])];
        return cuts.Length == 0 ? [line] : line.Split(cuts) ?? [line];
    }

    /// <summary>What is left of a level line.</summary>
    public Curve[] Outside(Curve line)
    {
        BoundingBox box = line.GetBoundingBox(true);
        Curve[] near = [.. all.Where(o => Meet(o.Box, box)).Select(o => o.Outline)];
        if (near.Length == 0)
        {
            return [line];
        }
        double z = line.PointAtStart.Z;
        Curve flat = line.DuplicateCurve();
        flat.Translate(0, 0, -z);
        (Curve Piece, bool Covered)[] pieces = [.. Pieces(flat, near, tolerance).SelectMany(Chunks).SelectMany(p => Sorted(p, near, MaxDepth))];
        Curve[] left = [.. pieces.Where(p => !p.Covered).Select(p => p.Piece)];
        if (left.Length == pieces.Length)
        {
            return [line];
        }
        Curve[] joined = left.Length < 2 ? left : Curve.JoinCurves(left, tolerance);
        Array.ForEach(joined, c => c.Translate(0, 0, z));
        return joined;
    }

    /// <summary>
    /// A bent piece in parts of equal size. Where a wall has the true circle of a round column and the column a polygon, the
    /// cuts between them can fall off a little, and then a piece is half on the column and half off it.
    /// </summary>
    private static IEnumerable<Curve> Chunks(Curve piece)
    {
        if (piece is LineCurve || piece.GetLength() < 1e-9)
        {
            return [piece];
        }
        Curve[]? parts = piece.Split([.. Enumerable.Range(1, ChunkCount - 1).Select(i => piece.Domain.ParameterAt((double)i / ChunkCount))]);
        return parts is { Length: > 0 } ? parts : [piece];
    }

    /// <summary>
    /// A piece as covered and free parts. A bent piece that is only partly covered is halved, until the parts are as small as
    /// the tolerance, so that the line between them falls where the column ends.
    /// </summary>
    private IEnumerable<(Curve Piece, bool Covered)> Sorted(Curve piece, Curve[] near, int depth)
    {
        bool[] each = [.. Samples.Select(f => IsOn(piece, f, near))];
        if (each.All(c => c))
        {
            return [(piece, true)];
        }
        if (!each.Any(c => c) || piece is LineCurve || depth == 0 || piece.GetLength() < 4 * tolerance)
        {
            return [(piece, false)];
        }
        Curve[]? halves = piece.Split(piece.Domain.Mid);
        return halves is { Length: 2 } ? halves.SelectMany(h => Sorted(h, near, depth - 1)) : [(piece, false)];
    }

    /// <summary>
    /// Whether a piece lies inside the columns or along their outlines. One point is not enough: Rhino can miss where a line only
    /// touches a column, and then the middle of a piece can be just that place.
    /// </summary>
    private bool IsOn(Curve piece, double f, Curve[] near)
    {
        double t = piece.Domain.ParameterAt(f);
        Point3d at = piece.PointAt(t);
        // A round column is a polyline here, and the wall that it cuts has the true circle: they differ by a little. That counts
        // only for what runs along the column, or the face of a wall would end short of it.
        return near.Any(o => o.Contains(at, Plane.WorldXY, tolerance) != PointContainment.Outside
            || (o.ClosestPoint(at, out double there, tolerance * Loose) && o.TangentAt(there).IsParallelTo(piece.TangentAt(t), Along) != 0));
    }

    /// <summary>The same for lines that are drawn in a view.</summary>
    public Line[] Outside(IReadOnlyCollection<Line> lines) => all.Length == 0 ? [.. lines]
        : [.. lines.SelectMany(l => Outside(new LineCurve(l))).Select(c => new Line(c.PointAtStart, c.PointAtEnd))];

    /// <summary>The same for lines through points.</summary>
    public Point3d[][] Outside(Point3d[][] lines) => all.Length == 0 ? lines
        : [.. lines.SelectMany(l => Outside(new PolylineCurve(l))).Select(c => c.TryGetPolyline(out Polyline line) ? line.ToArray() : [])];

    private static BoundingBox Wider(BoundingBox box, double by)
    {
        box.Inflate(by);
        return box;
    }

    private static bool Meet(BoundingBox a, BoundingBox b) =>
        a.Min.X <= b.Max.X && b.Min.X <= a.Max.X && a.Min.Y <= b.Max.Y && b.Min.Y <= a.Max.Y;
}
