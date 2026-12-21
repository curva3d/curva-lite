using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Texts of drawings and section lines as filled letters. Rhino shows a real text in a layout at its height on paper when the document
/// scales annotations there, so a text that has a size in the model would be too small to see.
/// </summary>
internal static class FilledText
{
    /// <summary>The letters of a text. The text itself when Rhino has no outlines for it, so that it is never lost.</summary>
    public static GeometryBase[] Of(RhinoDoc doc, TextEntity text)
    {
        // The style with what the text has of its own, as a template can enlarge all others.
        Curve[] outlines = text.CreateCurves(text.GetDimensionStyle(doc.DimStyles.Current), false, 1, 0) ?? [];
        Hatch[] letters = outlines.Length > 0 ? Hatch.Create(outlines, SolidPattern(doc), 0, 1, text.TextHeight / 1000) ?? [] : [];
        return letters.Length > 0 ? letters : [text];
    }

    /// <summary>The letters of the lines of a label that lies on the XY plane of its object.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="texts">The lines, in metres.</param>
    /// <param name="scale">How many of the document's units are in a metre.</param>
    public static GeometryBase[] Of(RhinoDoc doc, SectionText[] texts, double scale) =>
        Of(doc, texts, scale, null, "centre");

    /// <summary>The same in a font, with the lines against each other at their left ends, their middles or their right ends.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="texts">The lines, in metres, each centred on its place.</param>
    /// <param name="scale">How many of the document's units are in a metre.</param>
    /// <param name="font">The name of the font, or null.</param>
    /// <param name="alignment"><c>left</c>, <c>centre</c> or <c>right</c>.</param>
    public static GeometryBase[] Of(RhinoDoc doc, SectionText[] texts, double scale, string? font, string alignment)
    {
        GeometryBase[][] lines = [.. texts.Where(t => t.Text.Trim().Length > 0).Select(t =>
            Of(doc, LevelText.Make(t.Text, new Plane(new Point3d(t.At[0], t.At[1], 0) * scale, Vector3d.ZAxis), t.Height * scale, font: font)))];
        if (alignment is not ("left" or "right") || lines.Length < 2)
        {
            return [.. lines.SelectMany(l => l)];
        }
        BoundingBox[] boxes = [.. lines.Select(l => l.Aggregate(BoundingBox.Empty, (b, g) => { b.Union(g.GetBoundingBox(true)); return b; }))];
        double wide = boxes.Max(b => b.Max.X - b.Min.X);
        for (int i = 0; i < lines.Length; i++)
        {
            // The widest line stays where it is, and the others go to its left or right end.
            double move = alignment == "left" ? (-wide / 2) - boxes[i].Min.X : (wide / 2) - boxes[i].Max.X;
            Array.ForEach(lines[i], g => g.Translate(move, 0, 0));
        }
        return [.. lines.SelectMany(l => l)];
    }

    /// <summary>The pattern that fills completely. It is added when the document has none.</summary>
    public static int SolidPattern(RhinoDoc doc)
    {
        HatchPattern solid = HatchPattern.Defaults.Solid;
        return doc.HatchPatterns.FindName(solid.Name)?.Index ?? doc.HatchPatterns.Add(solid);
    }
}
