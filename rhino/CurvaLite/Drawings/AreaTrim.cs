using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace CurvaLite.Drawings;

/// <summary>Keeps what is inside the area of a drawing. Everything is flat by then, in the drawing's own plane.</summary>
/// <param name="area">The area. Its height is not limited for a section.</param>
/// <param name="tolerance">What lies this near the edge is inside.</param>
internal sealed class AreaTrim(BoundingBox area, double tolerance)
{
    private readonly BoundingBox inside = new(
        area.Min - new Vector3d(tolerance, tolerance, tolerance), area.Max + new Vector3d(tolerance, tolerance, tolerance));

    private readonly Line[] sides =
    [
        new(area.Corner(true, true, true), area.Corner(false, true, true)),
        new(area.Corner(false, true, true), area.Corner(false, false, true)),
        new(area.Corner(false, false, true), area.Corner(true, false, true)),
        new(area.Corner(true, false, true), area.Corner(true, true, true)),
    ];

    public bool Has(Point3d place) => inside.Contains(place);

    /// <summary>The pieces of a curve that are inside.</summary>
    public IEnumerable<Curve> Inside(Curve curve)
    {
        BoundingBox box = curve.GetBoundingBox(true);
        if (inside.Contains(box))
        {
            return [curve];
        }
        if (!BoundingBox.Intersection(inside, box).IsValid)
        {
            return [];
        }
        List<double> cuts = [];
        foreach (Line side in sides)
        {
            foreach (IntersectionEvent at in Intersection.CurveLine(curve, side, tolerance, tolerance) ?? Enumerable.Empty<IntersectionEvent>())
            {
                cuts.Add(at.ParameterA);
                if (at.IsOverlap)
                {
                    cuts.AddRange([at.OverlapA.T0, at.OverlapA.T1]);
                }
            }
        }
        Curve[] pieces = cuts.Count == 0 ? [curve] : curve.Split(cuts) ?? [curve];
        return pieces.Where(p => inside.Contains(p.PointAt(p.Domain.Mid)));
    }

    /// <summary>The parts of a flat face that are inside.</summary>
    public IEnumerable<Brep> Inside(Brep face)
    {
        BoundingBox box = face.GetBoundingBox(true);
        if (inside.Contains(box))
        {
            return [face];
        }
        if (!BoundingBox.Intersection(inside, box).IsValid)
        {
            return [];
        }
        Brep whole = Brep.CreateFromCornerPoints(sides[0].From, sides[1].From, sides[2].From, sides[3].From, tolerance);
        return Brep.CreatePlanarIntersection(face, whole, Plane.WorldXY, tolerance) ?? [];
    }
}
