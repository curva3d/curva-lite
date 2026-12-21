using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>The tags of a plan drawing, flat in the drawing's own plane.</summary>
internal sealed class PlanTags
{
    private readonly List<(TagShape Shape, Point3d At)> all = [];

    /// <summary>Copy what is needed from the document.</summary>
    public PlanTags(RhinoDoc doc, PlacedTag[] tags, DrawingView view)
    {
        Units units = Units.Of(doc);
        Transform seen = PlanSpaces.Seen(units, view);
        foreach (PlacedTag tag in tags)
        {
            Transform place = seen * units.Place(tag.Frame);
            TagShape shape = TagShape.Make(doc, tag.Drawn, units.Scale);
            Array.ForEach(shape.Frame, f => f.Transform(place));
            Array.ForEach(shape.Letters, l => l.Transform(place));
            all.Add((shape, place * Point3d.Origin));
        }
    }

    /// <summary>Their parts. A tag is there as a whole when its middle is inside the area of the drawing, or not at all.</summary>
    public IEnumerable<DrawnPart> Inside(AreaTrim area) => all.Where(t => area.Has(t.At)).SelectMany(t =>
        t.Shape.Letters.Select(l => new DrawnPart(PartKind.TagLabel, l))
            .Concat(t.Shape.Frame.Select(f => new DrawnPart(PartKind.TagFrame, f))));
}
