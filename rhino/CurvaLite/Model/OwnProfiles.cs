using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Model;

/// <summary>Makes the outline of an own profile from a curve of the model.</summary>
internal static class OwnProfiles
{
    /// <summary>Corners closer than this are one, in metres.</summary>
    private const double Same = 1e-6;

    /// <summary>
    /// The profile that a flat closed curve draws, at the size it was drawn at. The outline is across and up as the curve lies in a view
    /// that shows it from the front: a curve in the ground plane keeps its x and y, one in a front plane its x and z, and one in a side
    /// plane its y and z. Another plane takes its own axes. The lower left corner of the outline is at the origin.
    /// </summary>
    /// <returns>The profile, or what is wrong with the curve.</returns>
    public static (OwnProfile? Profile, string? Problem) FromCurve(RhinoDoc doc, Curve curve, string name)
    {
        double tolerance = doc.ModelAbsoluteTolerance;
        if (!curve.IsClosed)
        {
            return (null, "The curve is not closed.");
        }
        if (!curve.TryGetPlane(out Plane plane, tolerance))
        {
            return (null, "The curve is not flat.");
        }
        (Vector3d u, Vector3d v) = Axes(plane);
        PolylineCurve? lines = curve.TryGetPolyline(out Polyline whole) ? new PolylineCurve(whole)
            : curve.ToPolyline(0, 0, RhinoMath.ToRadians(5), 0, 0, tolerance, 0, 0, true);
        if (lines is null)
        {
            return (null, "The curve cannot be made into corners.");
        }
        Units units = Units.Of(doc);
        List<double[]> corners = [];
        for (int i = 0; i < lines.PointCount; i++)
        {
            Point3d p = lines.Point(i);
            double[] corner = [(p.X * u.X + p.Y * u.Y + p.Z * u.Z) / units.Scale, (p.X * v.X + p.Y * v.Y + p.Z * v.Z) / units.Scale];
            if (corners.Count == 0 || Math.Abs(corner[0] - corners[^1][0]) > Same || Math.Abs(corner[1] - corners[^1][1]) > Same)
            {
                corners.Add(corner);
            }
        }
        if (corners.Count > 1 && Math.Abs(corners[0][0] - corners[^1][0]) <= Same && Math.Abs(corners[0][1] - corners[^1][1]) <= Same)
        {
            corners.RemoveAt(corners.Count - 1);
        }
        double x = corners.Min(c => c[0]), y = corners.Min(c => c[1]);
        return (new OwnProfile(name, [.. corners.Select(c => new[] { c[0] - x, c[1] - y })]), null);
    }

    /// <summary>The axes that a curve in this plane is read in.</summary>
    private static (Vector3d U, Vector3d V) Axes(Plane plane)
    {
        Vector3d normal = plane.Normal;
        if (normal.IsParallelTo(Vector3d.ZAxis, 1e-6) != 0)
        {
            return (Vector3d.XAxis, Vector3d.YAxis);
        }
        if (normal.IsParallelTo(Vector3d.YAxis, 1e-6) != 0)
        {
            return (Vector3d.XAxis, Vector3d.ZAxis);
        }
        return normal.IsParallelTo(Vector3d.XAxis, 1e-6) != 0 ? (Vector3d.YAxis, Vector3d.ZAxis) : (plane.XAxis, plane.YAxis);
    }
}
