using System.Drawing;
using System.Globalization;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>How a part looks where it is cut: Rhino's own section style, from where the part says that it comes.</summary>
/// <param name="Pattern">The number of the hatch pattern, or -1 for none.</param>
/// <param name="IsSolid">Whether the pattern is a fill.</param>
/// <param name="Scale">How much larger the pattern is.</param>
/// <param name="Turn">How far it is turned, in radians.</param>
/// <param name="Lines">The colour of the pattern, or null for that of the part.</param>
/// <param name="Mode">What is behind the pattern.</param>
/// <param name="Back">The colour behind it, or null for that of the part.</param>
/// <param name="HasOutline">Whether the cut has an outline.</param>
/// <param name="Outline">The colour of the outline, or null for that of the object.</param>
/// <param name="Width">How many times wider the outline is than usual.</param>
internal sealed record CutLook(
    int Pattern, bool IsSolid, double Scale, double Turn, Color? Lines, SectionBackgroundFillMode Mode, Color? Back, bool HasOutline,
    Color? Outline, double Width)
{
    /// <summary>The most lines of a pattern in one face. A finer one stays a hatch, as so many lines would make Rhino slow.</summary>
    private const int MostLines = 3000;

    /// <summary>The look of a part of an object, or null when it has no section style. Then it is filled in a light colour.</summary>
    public static CutLook? Of(RhinoObject part, RhinoObject item)
    {
        RhinoDoc doc = item.Document;
        using SectionStyle? style = StyleOf(part.Attributes, part == item ? null : item.Attributes, doc);
        if (style is null)
        {
            return null;
        }
        int pattern = style.HatchIndex >= 0 && style.HatchIndex < doc.HatchPatterns.Count ? style.HatchIndex : -1;
        return new CutLook(
            pattern, pattern >= 0 && doc.HatchPatterns[pattern].FillType == HatchPatternFillType.Solid, style.HatchScale,
            style.HatchRotationRadians, Given(style.HatchPatternColor), style.BackgroundFillMode, Given(style.BackgroundFillColor),
            style.BoundaryVisible, Given(style.BoundaryColor), style.BoundaryWidthScale);
    }

    /// <summary>
    /// Whether two hatches are the same, so that no line is between the parts. The colour does not count. Parts without any hatch
    /// are the same when their material is (see <see cref="SameHatch"/>): that is for the caller.
    /// </summary>
    public static bool IsSame(CutLook? a, CutLook? b) => a is { Pattern: >= 0 } && b is not null && a.Pattern == b.Pattern
        && Math.Abs(a.Scale - b.Scale) < 1e-6 && Math.Abs(a.Turn - b.Turn) < 1e-6;

    /// <summary>
    /// The outline of an object whose parts look like this. It goes around all of them, so it only takes a colour and a width that they
    /// have in common, and goes when none has one.
    /// </summary>
    public static (bool HasOutline, Color? Colour, double Width) OutlineOf(CutLook?[] parts)
    {
        if (parts.Length > 0 && Array.TrueForAll(parts, p => p is { HasOutline: false }))
        {
            return (false, null, 1);
        }
        (Color?, double)[] kinds = [.. parts.Where(p => p is not { HasOutline: false }).Select(p => (p?.Outline, p?.Width ?? 1)).Distinct()];
        return kinds is [var (colour, width)] ? (true, colour, width) : (true, null, 1);
    }

    /// <summary>A text that tells hatches apart, without their colours.</summary>
    public string Key(RhinoDoc doc) => Pattern < 0 ? "no hatch"
        : string.Create(CultureInfo.InvariantCulture, $"{doc.HatchPatterns[Pattern].Name} {Scale:0.######} {Turn:0.######}");

    /// <summary>The pattern in a flat face, as lines where that can be.</summary>
    /// <param name="face">A face on the XY plane.</param>
    /// <param name="origin">Where the pattern starts. It is the same point of the model in a view and in a drawing.</param>
    public GeometryBase[] Fill(Brep face, Point3d origin)
    {
        if (Pattern < 0 || Hatch.CreateFromBrep(face, 0, Pattern, Turn, Scale, origin) is not { } made)
        {
            return [];
        }
        if (IsSolid)
        {
            return [made];
        }
        // A file can have hatch scaling on, and then Rhino shows a hatch in its size on paper, so lines are safer.
        GeometryBase[] lines = made.Explode() ?? [];
        return lines.Length is > 0 and <= MostLines ? lines : [made];
    }

    private static SectionStyle? StyleOf(ObjectAttributes own, ObjectAttributes? parent, RhinoDoc doc) => own.SectionAttributesSource switch
    {
        ObjectSectionAttributesSource.FromObject => own.GetCustomSectionStyle(),
        ObjectSectionAttributesSource.FromParent when parent is not null => StyleOf(parent, null, doc),
        // The cuts of Curva Lite are no objects, so they have no style to give.
        ObjectSectionAttributesSource.FromSectioner => null,
        _ => doc.Layers.FindIndex(own.LayerIndex)?.GetCustomSectionStyle(),
    };

    private static Color? Given(Color colour) => colour.IsEmpty || colour.A == 0 ? null : colour;
}
