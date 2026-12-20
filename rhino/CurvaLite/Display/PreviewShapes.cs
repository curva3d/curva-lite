using System.Drawing;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>Something of a preview that is no line: a fill or letters, which are placed while they are drawn.</summary>
/// <param name="Colour">Its own colour, or null for that of the preview.</param>
internal sealed record PreviewShape(GeometryBase Part, Color? Colour, Transform Place);

/// <summary>
/// The fills and the texts of a preview, as the objects themselves will have them. The letters take Rhino longer than
/// lines, so what looked the same before is not made again.
/// </summary>
internal static class PreviewShapes
{
    private const int Most = 500;

    private static readonly Dictionary<string, (GeometryBase Part, Color? Colour)[]> Made = [];

    /// <summary>The fill, the border and the letters of a space, and the labels of a tag or a guide.</summary>
    public static IEnumerable<PreviewShape> Of(RhinoDoc doc, PreviewObject item, Units units)
    {
        Transform place = units.Place(item.Frame);
        IEnumerable<PreviewShape> all = item.Space is { } space
            ? Find(doc, units, space, () => OfSpace(doc, space, units.Scale)).Select(p => new PreviewShape(p.Part, p.Colour, place)) : [];
        foreach (GuideLabel label in item.Labels ?? [])
        {
            Transform at = place * units.Place(label.Frame);
            all = all.Concat(Find(doc, units, label.Drawn, () => OfLabel(TagShape.Make(doc, label.Drawn, units.Scale)))
                .Select(p => new PreviewShape(p.Part, p.Colour, at)));
        }
        return all;
    }

    public static void Draw(DisplayPipeline display, PreviewShape shape, Color colour)
    {
        display.PushModelTransform(shape.Place);
        Draw(display, shape.Part, shape.Colour ?? colour);
        display.PopModelTransform();
    }

    /// <summary>Draw a fill, letters or a line in one colour.</summary>
    public static void Draw(DisplayPipeline display, GeometryBase part, Color colour)
    {
        switch (part)
        {
            case Hatch hatch:
                display.DrawHatch(hatch, colour, colour);
                break;
            case TextEntity text:
                display.DrawText(text, colour);
                break;
            case Curve curve:
                display.DrawCurve(curve, colour);
                break;
        }
    }

    private static (GeometryBase Part, Color? Colour)[] Find<T>(RhinoDoc doc, Units units, T drawn, Func<(GeometryBase, Color?)[]> make)
    {
        string key = $"{doc.RuntimeSerialNumber}:{units.Scale}:{JsonSerializer.Serialize(drawn)}";
        if (!Made.TryGetValue(key, out (GeometryBase, Color?)[]? known))
        {
            if (Made.Count > Most)
            {
                Made.Clear();
            }
            Made[key] = known = make();
        }
        return known;
    }

    private static (GeometryBase, Color?)[] OfSpace(RhinoDoc doc, DrawnSpace space, double scale)
    {
        SpaceShape shape = SpaceShape.Make(doc, space, scale);
        Color? colour = SpaceShape.Colour(space.Hatch);
        IEnumerable<GeometryBase> fills = SpaceShape.Pattern(doc, space.Hatch.Pattern) is { } pattern
            ? shape.Floor.SelectMany(f => SpaceShape.Fill(f, space.Hatch, pattern, scale, Point3d.Origin)) : [];
        return [.. fills.Select(f => (f, colour)), .. shape.Border is { } border ? [(border, null)] : Array.Empty<(GeometryBase, Color?)>(),
            .. shape.Letters.Select(l => (l, (Color?)null))];
    }

    private static (GeometryBase, Color?)[] OfLabel(TagShape shape) =>
        [.. shape.Border is { } border ? [(border, null)] : Array.Empty<(GeometryBase, Color?)>(), .. shape.Letters.Select(l => (l, (Color?)null))];
}
