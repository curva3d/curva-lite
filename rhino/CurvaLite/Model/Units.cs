using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>Between the core's metres and a document's own unit.</summary>
internal readonly record struct Units(double Scale)
{
    public static Units Of(RhinoDoc doc) => new(RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem));

    /// <summary>Whether this is the unit that has so many in a metre.</summary>
    public bool Same(double scale) => Same(Scale, scale);

    public Point3d Point(double[] metres) => new Point3d(metres[0], metres[1], metres[2]) * Scale;

    public double[] Metres(Point3d p) => [p.X / Scale, p.Y / Scale, p.Z / Scale];

    /// <summary>Where a block with this frame is placed.</summary>
    public Transform Place(Frame frame)
    {
        Transform place = Transform.Identity;
        if (frame.Axes is [double[] own, double[] side])
        {
            Vector3d up = Vector3d.CrossProduct(new(own[0], own[1], own[2]), new(side[0], side[1], side[2]));
            (place.M00, place.M10, place.M20) = (own[0], own[1], own[2]);
            (place.M01, place.M11, place.M21) = (side[0], side[1], side[2]);
            (place.M02, place.M12, place.M22) = (up.X, up.Y, up.Z);
        }
        else
        {
            (place.M00, place.M10) = (frame.XAxis[0], frame.XAxis[1]);
            (place.M01, place.M11) = (-frame.XAxis[1], frame.XAxis[0]);
        }
        Point3d origin = Point(frame.Origin);
        (place.M03, place.M13, place.M23) = (origin.X, origin.Y, origin.Z);
        return place;
    }

    /// <summary>Lines of the core, from the frame of a block into the document.</summary>
    public Point3d[][] Lines(Transform place, double[][][] lines)
    {
        Units units = this;
        return [.. lines.Select(line => line.Select(p => place * units.Point(p)).ToArray())];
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
    /// What another unit did to a block that was not written in this document, or not since its unit changed.
    /// </summary>
    /// <param name="place">Where the block is placed.</param>
    /// <param name="unit">The unit its record was written in, when that is known.</param>
    /// <returns>How much Rhino scaled the block, and how much larger the real object became.</returns>
    public (double Size, double Factor) FromUnit(Transform place, double? unit)
    {
        double size = SizeOf(place);
        double scale = Scale;
        double written = unit ?? scale;
        if (Same(size * written, scale))
        {
            // Scaled with its file, so the real size stayed.
            return (size, 1);
        }
        bool isUnit = !Same(size, 1)
            && Enum.GetValues<UnitSystem>().Any(u => Same(size * RhinoMath.UnitScale(UnitSystem.Meters, u), scale));
        if (!isUnit)
        {
            return (1, written / scale);
        }
        return (size, unit is null ? 1 : written * size / scale);
    }

    /// <summary>How many times larger a placed block is than its definition.</summary>
    public static double SizeOf(Transform place) => Math.Cbrt(Math.Abs(place.Determinant));

    /// <summary>
    /// A block that comes from a file in another unit is scaled by Rhino. Its record is in metres, so only
    /// its place counts: this takes the scale out again.
    /// </summary>
    public Transform WithoutUnitChange(Transform place, double? unit)
    {
        double size = FromUnit(place, unit).Size;
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                place[row, column] /= size;
            }
        }
        return place;
    }

    private static bool Same(double a, double b) => b > 0 && Math.Abs((a / b) - 1) < 1e-6;
}
