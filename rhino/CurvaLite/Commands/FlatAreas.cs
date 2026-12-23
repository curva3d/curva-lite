using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>An area in plan, and the height of what it was read from. A sloped one is the outline that core takes for it.</summary>
internal sealed record FlatArea(JsonObject Area, double Height, bool IsSloped = false);

/// <summary>Reads closed curves and flat surfaces as areas with straight edges, and counts what is not one.</summary>
/// <param name="doc">The document.</param>
/// <param name="allowsArcs">Whether something curved becomes short straight edges. Else it is skipped.</param>
/// <param name="objects">What has the straight edges, for the message about arcs.</param>
/// <param name="canSlope">Whether a curve can slope, as only its outline seen from above counts.</param>
/// <param name="keepsSlope">Whether a sloped curve or surface gives a sloped area, as for slabs.</param>
internal sealed class FlatAreas(RhinoDoc doc, bool allowsArcs = false, bool canSlope = false, string objects = "slabs", bool keepsSlope = false)
{
    /// <summary>A plane that leans less than this from standing on end has no outline from above.</summary>
    private const double Upright = 1e-6;

    private readonly Units units = Units.Of(doc);

    public Skipped Skipped { get; } = new();

    /// <summary>The areas of what the user picked.</summary>
    public List<FlatArea> Of(IEnumerable<GeometryBase> shapes)
    {
        Skipped.Clear();
        return [.. shapes.Select(s => s is Curve curve ? Of(curve) : Of(s)).OfType<FlatArea>()];
    }

    private FlatArea? Of(Curve curve)
    {
        if (!curve.IsClosed)
        {
            Skipped.Add("curve that is not closed", "curves that are not closed");
        }
        else if (!canSlope && !keepsSlope && !CurvePicking.IsLevel(curve, doc))
        {
            Skipped.Add("curve that is not level", "curves that are not level");
        }
        else if (!curve.TryGetPlane(out Plane plane, doc.ModelAbsoluteTolerance))
        {
            Skipped.Add("curve that is not flat", "curves that are not flat");
        }
        else if (Math.Abs(plane.ZAxis.Z) < Upright)
        {
            Skipped.Add("curve that is upright", "curves that are upright");
        }
        else if (Ring(curve) is { } ring)
        {
            if (keepsSlope && !CurvePicking.IsLevel(curve, doc))
            {
                return Sloped([ring], ring[0][2]);
            }
            return new FlatArea(Edits.Area([ring]), curve.PointAtStart.Z);
        }
        else
        {
            Skipped.Add($"curve with arcs, as {objects} have straight edges", $"curves with arcs, as {objects} have straight edges");
        }
        return null;
    }

    private FlatArea? Of(GeometryBase shape)
    {
        Brep? surface = Brep.TryConvertBrep(shape);
        bool isLevel = surface is { Faces.Count: 1 } && CurvePicking.IsLevel(surface, doc);
        if (surface is not { Faces.Count: 1 } || (!isLevel && !Slopes(surface.Faces[0])))
        {
            Skipped.Add(keepsSlope ? "surface that is not flat, or upright" : "surface that is not flat and level",
                keepsSlope ? "surfaces that are not flat, or upright" : "surfaces that are not flat and level");
            return null;
        }
        BrepFace face = surface.Faces[0];
        double[][]?[] rings = [.. face.Loops.OrderBy(l => l.LoopType != BrepLoopType.Outer).Select(l => Ring(l.To3dCurve()))];
        if (rings.Contains(null))
        {
            Skipped.Add($"surface with arcs, as {objects} have straight edges", $"surfaces with arcs, as {objects} have straight edges");
            return null;
        }
        double[][][] all = [.. rings.OfType<double[][]>()];
        double height = surface.Vertices[0].Location.Z;
        return isLevel ? new FlatArea(Edits.Area(all), height) : Sloped(all, height);
    }

    private bool Slopes(BrepFace face) =>
        keepsSlope && face.TryGetPlane(out Plane plane, doc.ModelAbsoluteTolerance) && Math.Abs(plane.ZAxis.Z) >= Upright;

    private static FlatArea Sloped(double[][][] rings, double height) => new(Edits.Sloped(rings), height, IsSloped: true);

    /// <summary>The corners of a closed curve, or null when a part of it is not straight.</summary>
    private double[][]? Ring(Curve curve)
    {
        Line?[] pieces = [.. CurvePicking.Pieces(curve, doc.ModelAbsoluteTolerance)];
        if (pieces.Contains(null) && allowsArcs)
        {
            return [.. SpatialElements.Points(curve, units.Scale).SkipLast(1).Select(units.Metres)];
        }
        return pieces.Contains(null) ? null : [.. pieces.OfType<Line>().Select(l => units.Metres(l.From))];
    }
}
