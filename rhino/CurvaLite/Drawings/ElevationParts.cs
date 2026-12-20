using CurvaLite.Core;
using System.Drawing;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// The lines and letters of an opening elevation. The core works out all of it; here it only becomes Rhino geometry, with
/// the kinds of parts that plan and section drawings have, so that it prints alike.
/// </summary>
internal static class ElevationParts
{
    public static DrawnPart[] Make(RhinoDoc doc, Elevation elevation)
    {
        Units units = Units.Of(doc);
        double scale = units.Scale;
        List<DrawnPart> parts = [];
        foreach (ElevationLine line in elevation.Lines)
        {
            // An unknown kind from a newer core is drawn as a thin line.
            PartKind kind = Enum.TryParse(line.Kind, true, out PartKind known) ? known : PartKind.Beyond;
            Polyline points = [.. line.Points.Select(p => new Point3d(p[0], p[1], 0) * scale)];
            if (points.Count > 1)
            {
                Color? colour = line.Colour is { Length: 7 } hex ? ColorTranslator.FromHtml(hex) : null;
                parts.Add(new DrawnPart(kind, new PolylineCurve(points), colour, line.Width));
            }
        }
        parts.AddRange(FilledText.Of(doc, elevation.Texts, scale).Select(l => new DrawnPart(PartKind.DimensionText, l)));
        TagShape reference = TagShape.Make(doc, elevation.Reference.Drawn, scale);
        Transform place = units.Place(elevation.Reference.Frame);
        reference.Border?.Transform(place);
        Array.ForEach(reference.Letters, l => l.Transform(place));
        parts.AddRange(reference.Letters.Select(l => new DrawnPart(PartKind.TagLabel, l)));
        if (reference.Border is { } border)
        {
            parts.Add(new DrawnPart(PartKind.TagFrame, border));
        }
        return [.. parts];
    }
}
