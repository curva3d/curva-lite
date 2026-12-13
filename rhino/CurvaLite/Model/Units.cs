using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>Between the core's metres and a document's own unit.</summary>
internal readonly record struct Units(double Scale)
{
    public static Units Of(RhinoDoc doc) => new(RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem));

    public Point3d Point(double[] metres) => new Point3d(metres[0], metres[1], metres[2]) * Scale;

    public double[] Metres(Point3d p) => [p.X / Scale, p.Y / Scale, p.Z / Scale];

    /// <summary>Where a block with this frame is placed.</summary>
    public Transform Place(Frame frame)
    {
        Vector3d x = new(frame.XAxis[0], frame.XAxis[1], 0);
        Transform place = Transform.Identity;
        (place.M00, place.M10) = (x.X, x.Y);
        (place.M01, place.M11) = (-x.Y, x.X);
        Point3d origin = Point(frame.Origin);
        (place.M03, place.M13, place.M23) = (origin.X, origin.Y, origin.Z);
        return place;
    }

    /// <summary>
    /// Whether two places are the same, to a tenth of a micrometre. Rhino and the core round differently.
    /// </summary>
    public bool SamePlace(Transform a, Transform b)
    {
        double distance = 1e-7 * Scale;
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                if (Math.Abs(a[row, column] - b[row, column]) > (column == 3 ? distance : 1e-9))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// A block that comes from a file in another unit is scaled by Rhino. Its record is in metres, so only
    /// its place counts: this takes the scale out again.
    /// </summary>
    public Transform WithoutUnitChange(Transform place)
    {
        double size = Math.Cbrt(Math.Abs(place.Determinant));
        double scale = Scale;
        bool fromOtherUnit = Math.Abs(size - 1) > 1e-6 && Enum.GetValues<UnitSystem>()
            .Select(u => RhinoMath.UnitScale(UnitSystem.Meters, u) / scale)
            .Any(ratio => ratio > 0 && Math.Abs((size * ratio) - 1) < 1e-6);
        if (!fromOtherUnit)
        {
            return place;
        }
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                place[row, column] /= size;
            }
        }
        return place;
    }
}