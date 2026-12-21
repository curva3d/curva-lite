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
        // A Rhino annotation style gives the font and the height of the letters; the texts are made larger or smaller to match.
        AnnotationLook? noted = AnnotationLook.Of(doc, tag.AnnotationStyle);
        double change = noted is null ? 1 : noted.Height / tag.Height;
        SectionText[] texts = noted is null ? tag.Texts : [.. tag.Texts.Select(t => t with { At = [.. t.At.Select(a => a * change)], Height = t.Height * change })];
        GeometryBase[] letters = FilledText.Of(doc, texts, scale, noted?.Font ?? tag.Font, tag.Alignment);
        double height = tag.Height * change * scale;
        BoundingBox box = BoundingBox.Empty;
        foreach (GeometryBase letter in letters)
        {
            box.Union(letter.GetBoundingBox(true));
        }
        double half = box.IsValid ? Math.Max(Math.Abs(box.Min.X), Math.Abs(box.Max.X)) : 0;
        // The lines count and not the letters, so that frames with other texts are as high.
        double up = (texts.Length == 0 ? 0 : texts.Max(t => Math.Abs(t.At[1])) * scale) + (height / 2) + (Margin * height);
        GeometryBase[] frame = tag.Frame == "block"
            ? OfBlock(doc, tag.Block)
            : Around(tag.Frame, half, up, Margin * height) is { } curve ? [curve] : [];
        return new TagShape(frame, letters);
    }

    /// <summary>A short text that changes when the block of the file changes, or when it goes. It is in the name of a tag's definition.</summary>
    public static string BlockKey(RhinoDoc doc, string name)
    {
        InstanceDefinition? definition = doc.InstanceDefinitions.Find(name);
        if (definition is null || definition.IsDeleted)
        {
            return "none";
        }
        System.Text.StringBuilder all = new();
        foreach (RhinoObject part in definition.GetObjects())
        {
            BoundingBox box = part.Geometry.GetBoundingBox(true);
            all.Append(part.Geometry.ObjectType).Append(box.Min).Append(box.Max);
            if (part.Geometry is Curve curve)
            {
                all.Append(curve.GetLength().ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(curve.PointAtNormalizedLength(0.5));
            }
            else if (part.Geometry is TextEntity text)
            {
                all.Append(text.PlainText);
            }
        }
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(all.ToString())), 0, 6);
    }

    /// <summary>
    /// The lines and hatches of a block of the file, with its base point at the middle of the text. Text in it becomes letters. It keeps the size it was
    /// drawn at, and solids are left out. A block that the file no longer has leaves no frame.
    /// </summary>
    private static GeometryBase[] OfBlock(RhinoDoc doc, string? name)
    {
        InstanceDefinition? definition = name is null ? null : doc.InstanceDefinitions.Find(name);
        if (definition is null || definition.IsDeleted)
        {
            return [];
        }
        // Rhino keeps the geometry of a block with its base point at the origin, so the text is centred where the block was
        // drawn around its base point. A text of the block becomes filled letters, as the text of the tag does.
        return [.. definition.GetObjects()
            .Select(o => o.Geometry)
            .SelectMany(g => g switch
            {
                Curve or Hatch => new[] { g.Duplicate() },
                TextEntity text => FilledText.Of(doc, (TextEntity)text.Duplicate()),
                _ => Array.Empty<GeometryBase>(),
            })
            .Where(g => g is Curve or Hatch)];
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
