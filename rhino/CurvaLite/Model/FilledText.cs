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
    public static GeometryBase[] Of(RhinoDoc doc, SectionText[] texts, double scale) => [.. texts.Where(t => t.Text.Trim().Length > 0)
        .SelectMany(t => Of(doc, LevelText.Make(t.Text, new Plane(new Point3d(t.At[0], t.At[1], 0) * scale, Vector3d.ZAxis), t.Height * scale)))];

    /// <summary>The pattern that fills completely. It is added when the document has none.</summary>
    public static int SolidPattern(RhinoDoc doc)
    {
        HatchPattern solid = HatchPattern.Defaults.Solid;
        return doc.HatchPatterns.FindName(solid.Name)?.Index ?? doc.HatchPatterns.Add(solid);
    }
}
