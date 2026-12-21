using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// The guides of a plan or section drawing, flat in the drawing's own plane: in a plan as they lie, and in a section those
/// that run straight away from it, upright.
/// </summary>
internal sealed class PlanGuides
{
    private readonly List<Curve> lines = [];
    private readonly List<(TagShape Shape, Point3d At)> labels = [];

    /// <summary>Copy what is needed from the document.</summary>
    public PlanGuides(RhinoDoc doc, DrawnGuide[] guides, DrawingView view)
    {
        Units units = Units.Of(doc);
        Transform seen = PlanSpaces.Seen(units, view);
        foreach (DrawnGuide guide in guides)
        {
            lines.AddRange(units.Lines(seen, guide.Lines).Select(l => (Curve)new PolylineCurve(l)));
            foreach (GuideLabel label in guide.Labels)
            {
                Transform place = seen * units.Place(label.Frame);
                TagShape shape = TagShape.Make(doc, label.Drawn, units.Scale);
                Array.ForEach(shape.Frame, f => f.Transform(place));
                Array.ForEach(shape.Letters, l => l.Transform(place));
                labels.Add((shape, place * Point3d.Origin));
            }
        }
    }

    /// <summary>Their parts. A label is there as a whole when its middle is inside the area of the drawing, or not at all.</summary>
    public IEnumerable<DrawnPart> Inside(AreaTrim area) =>
        lines.SelectMany(area.Inside).Select(l => new DrawnPart(PartKind.GuideLine, l))
            .Concat(labels.Where(t => area.Has(t.At)).SelectMany(t =>
                t.Shape.Letters.Select(l => new DrawnPart(PartKind.GuideLabel, l))
                    .Concat(t.Shape.Frame.Select(f => new DrawnPart(PartKind.GuideFrame, f)))));
}
