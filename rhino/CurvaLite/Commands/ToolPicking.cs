using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets the user pick objects of Curva Lite of several kinds, and finds the paths of objects for the edit tools.</summary>
internal static class ToolPicking
{
    /// <summary>The kinds with a path that the edit tools work on.</summary>
    public static bool HasPath(ObjectKind kind) => kind is ObjectKind.Wall or ObjectKind.CurtainWall or ObjectKind.Beam or ObjectKind.Railing;

    /// <summary>Let the user pick objects of some kinds. What was selected before is used at once.</summary>
    /// <returns>The objects. None when the user stops.</returns>
    public static Guid[] Objects(RhinoDoc doc, string prompt, Func<ObjectKind, bool> can)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item) is { } record && can(record.Kind));
        Guid[] picked = get.GetMultiple(1, 0) == GetResult.Object ? [.. get.Objects().Select(o => o.ObjectId)] : [];
        // They must not count as picked for the next question.
        foreach (Guid id in picked)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }

    /// <summary>The path of a wall, curtain wall, beam or railing, in the document's units. Null for anything else.</summary>
    public static Curve? PathOf(DocumentModel model, Guid id)
    {
        if (model.Get(id) is not { } item)
        {
            return null;
        }
        Units units = model.Units;
        if (item.WallHandles is { } wall)
        {
            return new LineCurve(units.Point(wall.Start), units.Point(wall.End));
        }
        if (item.Kind == ObjectKind.Beam && item.MemberEnds is [double[] a, double[] b])
        {
            return new LineCurve(units.Point(a), units.Point(b));
        }
        return item.Kind == ObjectKind.Railing && item.PathPoints is { Length: > 1 } points
            ? new PolylineCurve(points.Select(units.Point)) : null;
    }

    /// <summary>The points of a curve that a path can follow, in metres: a straight line for a wall, a curtain wall or a beam, and straight pieces for a railing.</summary>
    /// <param name="why">Why not, for the user. Null when it can.</param>
    public static double[][]? PathFrom(Curve curve, ObjectKind kind, RhinoDoc doc, Units units, out string? why)
    {
        why = null;
        double tolerance = doc.ModelAbsoluteTolerance;
        if (curve.IsClosed)
        {
            why = "The curve is closed. Only an open curve can be a path.";
            return null;
        }
        Point3d[] points;
        if (kind == ObjectKind.Railing && curve.TryGetPolyline(out Polyline polyline))
        {
            points = [.. polyline];
        }
        else if (curve.IsLinear(tolerance))
        {
            points = [curve.PointAtStart, curve.PointAtEnd];
        }
        else if (curve.TryGetPolyline(out _))
        {
            why = "A polyline with a corner cannot be the path of a " + kind.Words().ToLowerInvariant() + ".";
            return null;
        }
        else
        {
            why = "Only straight pieces can be a path for now. Curved paths are not possible yet.";
            return null;
        }
        return [.. points.Select(units.Metres)];
    }
}
