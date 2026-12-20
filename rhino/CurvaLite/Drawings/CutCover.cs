using CurvaLite.Display;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// The faces where a drawing cuts objects. What lies further away is hidden behind them, but Rhino looks for hidden lines in
/// solids that are cut open, and sees through those.
/// </summary>
/// <param name="faces">The closed outlines of each face, flat: the outer ones and its holes.</param>
/// <param name="tolerance">How exactly lines are cut.</param>
internal sealed class CutCover(IEnumerable<Curve[]> faces, double tolerance)
{
    /// <summary>Where a piece is tested, as parts of its length. One point can be just where a line touches an outline.</summary>
    private static readonly double[] Samples = [0.25, 0.5, 0.75];

    private readonly (Curve[] Loops, BoundingBox Box)[] all = [.. faces.Where(f => f.Length > 0).Select(f => (f, BoxOf(f)))];

    /// <summary>What can be seen of a line behind the faces. One along an edge of a face stays.</summary>
    public Curve[] Outside(Curve line)
    {
        BoundingBox box = line.GetBoundingBox(true);
        Curve[][] near = [.. all.Where(f => BoundingBox.Intersection(f.Box, box).IsValid).Select(f => f.Loops)];
        if (near.Length == 0)
        {
            return [line];
        }
        Curve[] pieces = ColumnCover.Pieces(line, near.SelectMany(l => l), tolerance);
        Curve[] left = [.. pieces.Where(p => !Array.TrueForAll(Samples, f => IsCovered(p.PointAt(p.Domain.ParameterAt(f)), near)))];
        return left.Length == pieces.Length ? [line] : left.Length < 2 ? left : Curve.JoinCurves(left, tolerance);
    }

    private bool IsCovered(Point3d at, Curve[][] near) => Array.Exists(near, loops =>
        loops.Count(l => l.Contains(at, Plane.WorldXY, tolerance) == PointContainment.Inside) % 2 == 1);

    private static BoundingBox BoxOf(Curve[] loops)
    {
        BoundingBox box = BoundingBox.Empty;
        Array.ForEach(loops, l => box.Union(l.GetBoundingBox(true)));
        return box;
    }
}
