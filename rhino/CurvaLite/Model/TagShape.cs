using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// What a tag looks like, flat on the XY plane of its frame and in the document's unit: the same in the model and in a
/// plan drawing.
/// </summary>
/// <param name="Frame">What is around the text: a line, or the lines and hatches of a block. Empty without a frame.</param>
/// <param name="Letters">The text as filled letters.</param>
internal sealed record TagShape(GeometryBase[] Frame, GeometryBase[] Letters)
{
    /// <summary>The space between the text and its frame, in heights of its letters.</summary>
    private const double Margin = 0.5;

    public static TagShape Make(RhinoDoc doc, DrawnTag tag, double scale)
    {
        GeometryBase[] letters = FilledText.Of(doc, tag.Texts, scale);
        double height = tag.Height * scale;
        BoundingBox box = BoundingBox.Empty;
        foreach (GeometryBase letter in letters)
        {
            box.Union(letter.GetBoundingBox(true));
        }
        double half = box.IsValid ? Math.Max(Math.Abs(box.Min.X), Math.Abs(box.Max.X)) : 0;
        // The lines count and not the letters, so that frames with other texts are as high.
        double up = (tag.Texts.Length == 0 ? 0 : tag.Texts.Max(t => Math.Abs(t.At[1])) * scale) + (height / 2) + (Margin * height);
        GeometryBase[] frame = tag.Frame == "block"
            ? OfBlock(doc, tag.Block)
            : Around(tag.Frame, half, up, Margin * height) is { } curve ? [curve] : [];
        return new TagShape(frame, letters);
    }

    /// <summary>
    /// The lines and hatches of a block of the file, with its base point at the middle of the text. It keeps the size it was
    /// drawn at, and solids are left out. A block that the file no longer has leaves no frame.
    /// </summary>
    private static GeometryBase[] OfBlock(RhinoDoc doc, string? name)
    {
        InstanceDefinition? definition = name is null ? null : doc.InstanceDefinitions.Find(name);
        if (definition is null || definition.IsDeleted)
        {
            return [];
        }
        // The block is taken as it is drawn, with its base point at the origin: the text is centred there. Its base point is
        // not read yet, which the hand test must check with a block that has another base point.
        return [.. definition.GetObjects()
            .Select(o => o.Geometry)
            .Where(g => g is Curve or Hatch)
            .Select(g => g.Duplicate())];
    }

    /// <param name="frame">Which frame.</param>
    /// <param name="half">Half the width of the text.</param>
    /// <param name="up">Half the height of the frame.</param>
    /// <param name="margin">The space beside the text.</param>
    private static Curve? Around(string frame, double half, double up, double margin)
    {
        // A short text gets a frame that is at least as wide as it is high.
        double side = Math.Max(half + margin, up);
        switch (frame)
        {
            case "rectangle":
                return Closed([new(-side, -up, 0), new(side, -up, 0), new(side, up, 0), new(-side, up, 0)]);
            case "hexagon":
                double point = Math.Max(half + margin, up / 2);
                return Closed([new(-point, -up, 0), new(point, -up, 0), new(point + (up / 2), 0, 0), new(point, up, 0), new(-point, up, 0), new(-point - (up / 2), 0, 0)]);
            case "rounded":
                // The ends are half circles. The text can reach a little into them.
                double straight = Math.Max(half + margin - (up / 2), 0);
                if (straight == 0)
                {
                    return new ArcCurve(new Circle(Plane.WorldXY, up));
                }
                PolyCurve made = new();
                made.Append(new Line(-straight, -up, 0, straight, -up, 0));
                made.Append(new Arc(new Point3d(straight, -up, 0), new Point3d(straight + up, 0, 0), new Point3d(straight, up, 0)));
                made.Append(new Line(straight, up, 0, -straight, up, 0));
                made.Append(new Arc(new Point3d(-straight, up, 0), new Point3d(-straight - up, 0, 0), new Point3d(-straight, -up, 0)));
                return made;
            default:
                return null;
        }
    }

    private static PolylineCurve Closed(Point3d[] corners) => new(corners.Append(corners[0]));
}
