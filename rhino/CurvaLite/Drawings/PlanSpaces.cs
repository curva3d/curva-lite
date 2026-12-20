using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>The spaces of a plan drawing: their hatch, outline and label, flat in the drawing's own plane.</summary>
internal sealed class PlanSpaces
{
    private sealed record Placed(SpaceShape Shape, SpaceHatch Hatch, (int Index, bool IsSolid)? Pattern, bool HasOutline, Point3d Origin, Point3d Label);

    private readonly List<Placed> all = [];
    private readonly double unit;

    /// <summary>Copy what is needed from the document.</summary>
    public PlanSpaces(RhinoDoc doc, PlacedSpace[] spaces, DrawingView view)
    {
        Units units = Units.Of(doc);
        unit = units.Scale;
        Transform seen = Seen(units, view);
        foreach (PlacedSpace space in spaces)
        {
            Transform place = seen * units.Place(space.Frame);
            SpaceShape shape = SpaceShape.Make(doc, space.Drawn, unit);
            GeometryBase[] parts = [.. shape.Floor, .. shape.Outline, .. shape.Border is { } border ? (GeometryBase[])[border] : [], .. shape.Letters];
            Array.ForEach(parts, p => p.Transform(place));
            double[][] lines = [.. space.Drawn.Texts.Select(t => t.At)];
            Point3d label = lines.Length == 0 ? Point3d.Origin : units.Point([lines.Average(l => l[0]), lines.Average(l => l[1]), 0]);
            all.Add(new Placed(
                shape, space.Drawn.Hatch, SpaceShape.Pattern(doc, space.Drawn.Hatch.Pattern), space.Drawn.OutlineInPlan, place * Point3d.Origin, place * label));
        }
    }

    /// <summary>Their parts inside the area of the drawing. A label is there as a whole or not at all.</summary>
    public IEnumerable<DrawnPart> Inside(AreaTrim area)
    {
        foreach (Placed space in all)
        {
            if (space.Pattern is { } pattern)
            {
                foreach (GeometryBase hatch in space.Shape.Floor.SelectMany(area.Inside)
                    .SelectMany(f => SpaceShape.Fill(f, space.Hatch, pattern, unit, space.Origin)))
                {
                    yield return new DrawnPart(PartKind.SpaceHatch, hatch, SpaceShape.Colour(space.Hatch));
                }
            }
            foreach (Curve line in space.HasOutline ? space.Shape.Outline.SelectMany(area.Inside) : [])
            {
                yield return new DrawnPart(PartKind.SpaceOutline, line);
            }
            if (!area.Has(space.Label))
            {
                continue;
            }
            if (space.Shape.Border is { } border)
            {
                yield return new DrawnPart(PartKind.SpaceBorder, border);
            }
            foreach (GeometryBase letter in space.Shape.Letters)
            {
                yield return new DrawnPart(PartKind.SpaceLabel, letter);
            }
        }
    }

    /// <summary>How a drawing sees the model, flat in its own plane.</summary>
    internal static Transform Seen(Units units, DrawingView view) => Transform.PlanarProjection(Plane.WorldXY) * Transform.PlaneToPlane(
        new Plane(units.Point(view.Origin), Direction(view.XAxis), Direction(view.YAxis)), Plane.WorldXY);

    private static Vector3d Direction(double[] d) => new(d[0], d[1], d[2]);
}
