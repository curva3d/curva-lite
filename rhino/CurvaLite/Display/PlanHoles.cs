using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>A door, window or opening that a floor plan cuts at a height of its own, in the units of the file.</summary>
/// <param name="Id">The object.</param>
/// <param name="Wall">The wall that it is in.</param>
/// <param name="Shift">How far it has to be moved up to be cut with everything else.</param>
/// <param name="Low">Its lower edge, in metres.</param>
/// <param name="Hole">The corners of its hole where it is cut, at the cut of the level.</param>
/// <param name="Swing">Its swing, at the cut of the level.</param>
internal sealed record PlacedCut(Guid Id, Guid? Wall, double Shift, double Low, Point3d[] Hole, Point3d[][] Swing)
{
    public static PlacedCut Of(OwnCut cut, Units units) => new(
        cut.Id, cut.Wall, cut.Shift * units.Scale, cut.Low, [.. cut.Hole.Select(units.Point)], units.Lines(Transform.Identity, cut.Lines));

    /// <summary>The hole as a closed line, or nothing when it cuts none.</summary>
    public Curve? Outline => Hole.Length < 3 ? null : new PolylineCurve([.. Hole, Hole[0]]);

    /// <summary>All lines where one can click on it.</summary>
    public Point3d[][] Lines => Hole.Length < 3 ? Swing : [[.. Hole, Hole[0]], .. Swing];
}

/// <summary>The holes of a wall that its solid does not have at the cut of a floor plan.</summary>
internal sealed class PlanHoles(Curve[] holes)
{
    /// <summary>Another text for other holes.</summary>
    public string Key { get; } = string.Join(
        ' ', holes.SelectMany(h => ((PolylineCurve)h).ToPolyline()).Select(p => $"{p.X:R},{p.Y:R},{p.Z:R}"));

    /// <summary>The holes of each wall.</summary>
    public static Dictionary<Guid, PlanHoles> Of(IEnumerable<PlacedCut> cuts, Func<Curve, Curve>? place = null) => cuts
        .Where(c => c.Wall is not null && c.Outline is not null).GroupBy(c => c.Wall!.Value)
        .ToDictionary(g => g.Key, g => new PlanHoles([.. g.Select(c => place is null ? c.Outline! : place(c.Outline!))]));

    /// <summary>The closed outlines of a face without the holes.</summary>
    public Curve[] Outside(Curve[] loops, Plane plane, double tolerance) => holes.Aggregate(loops, (left, hole) => [.. left.SelectMany(loop =>
        Curve.PlanarClosedCurveRelationship(loop, hole, plane, tolerance) switch
        {
            RegionContainment.AInsideB => [],
            RegionContainment.BInsideA => [loop, hole],
            RegionContainment.MutualIntersection when Curve.CreateBooleanDifference(loop, hole, tolerance) is { Length: > 0 } rest => rest,
            _ => [loop],
        })]);

    /// <summary>The outlines of the parts of a face that are in the holes.</summary>
    public Curve[] Inside(Curve[] loops, Plane plane, double tolerance) => [.. holes.SelectMany(hole => loops.SelectMany(loop =>
        Curve.PlanarClosedCurveRelationship(loop, hole, plane, tolerance) switch
        {
            RegionContainment.AInsideB => [loop],
            RegionContainment.BInsideA => [hole],
            RegionContainment.MutualIntersection => Curve.CreateBooleanIntersection(loop, hole, tolerance) ?? [],
            _ => Array.Empty<Curve>(),
        }))];
}
