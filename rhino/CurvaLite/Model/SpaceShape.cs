using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// What a space looks like, flat on the XY plane of its frame and in the document's unit: the same in the model and in a
/// plan drawing.
/// </summary>
/// <param name="Floor">What the hatch fills.</param>
/// <param name="Outline">The edges of the floor.</param>
/// <param name="Border">The border of the label, or null without one.</param>
/// <param name="Letters">The label as filled letters.</param>
internal sealed record SpaceShape(Brep[] Floor, Curve[] Outline, Curve? Border, GeometryBase[] Letters)
{
    /// <summary>The space between a label and its border, in heights of its letters.</summary>
    private const double Margin = 0.5;

    /// <summary>The most lines of a pattern. A finer one stays a hatch, as so many objects would make Rhino slow.</summary>
    private const int MostLines = 3000;

    public static SpaceShape Make(RhinoDoc doc, DrawnSpace space, double scale)
    {
        // Rhino keeps the number when the file gets another unit: 0.01 mm becomes 0.01 m, which is too coarse here.
        double tolerance = Math.Min(doc.ModelAbsoluteTolerance, 0.001 * Units.Of(doc).Scale);
        // A Rhino annotation style gives the font and the height of the letters.
        AnnotationLook? noted = AnnotationLook.Of(doc, space.AnnotationStyle);
        double change = noted is null || space.Texts.Length == 0 || !(space.Texts[0].Height > 0) ? 1 : noted.Height / space.Texts[0].Height;
        SectionText[] texts = change == 1 ? space.Texts : [.. space.Texts.Select(t => t with { At = [.. t.At.Select(a => a * change)], Height = t.Height * change })];
        GeometryBase[] letters = FilledText.Of(doc, texts, scale, noted?.Font, "centre");
        Curve[] outline = [.. space.Rings.Select(r => new PolylineCurve(r.Select(p => new Point3d(p[0], p[1], 0) * scale)))];
        Rectangle3d? around = Around(letters, texts.FirstOrDefault()?.Height * scale ?? 0);
        Brep[] floor = space.Hatch.Pattern.Length > 0 && outline.Length > 0 ? Brep.CreatePlanarBreps(outline, tolerance) ?? [] : [];
        if (!space.HatchBelowLabel && around is { } label && Brep.CreatePlanarBreps(label.ToNurbsCurve(), tolerance) is [Brep hole])
        {
            floor = [.. floor.SelectMany(f => Without(f, hole, tolerance))];
        }
        return new SpaceShape(floor, outline, space.Border ? around?.ToPolyline().ToPolylineCurve() : null, letters);
    }

    /// <summary>
    /// The pattern of a hatch in the document. Rhino's own ones are added when they are not there. Null for no hatch, and
    /// for a pattern that neither Rhino nor the document has.
    /// </summary>
    public static (int Index, bool IsSolid)? Pattern(RhinoDoc doc, string name)
    {
        if (name.Length == 0)
        {
            return null;
        }
        if (doc.HatchPatterns.FindName(name) is { } known)
        {
            return (known.Index, known.FillType == HatchPatternFillType.Solid);
        }
        return Array.Find(Defaults, p => p.Name == name) is { } own && doc.HatchPatterns.Add(own) is >= 0 and int added
            ? (added, own.FillType == HatchPatternFillType.Solid) : null;
    }

    /// <summary>The names of the patterns that a hatch can have in a document.</summary>
    public static IEnumerable<string> PatternNames(RhinoDoc doc) =>
        doc.HatchPatterns.Where(p => !p.IsDeleted).Select(p => p.Name).Union(Defaults.Select(p => p.Name));

    /// <summary>
    /// What fills a part of the floor. A pattern is made of lines: a file can have hatch scaling on, and then Rhino shows the
    /// pattern of a hatch in its size on paper, so on a layout it is far too small.
    /// </summary>
    /// <param name="face">The part.</param>
    /// <param name="hatch">How it is filled.</param>
    /// <param name="pattern">Its pattern in the document.</param>
    /// <param name="scale">How many of the document's units are in a metre.</param>
    /// <param name="origin">A point that the pattern starts from, so that it lies the same in the model and in a drawing.</param>
    public static GeometryBase[] Fill(Brep face, SpaceHatch hatch, (int Index, bool IsSolid) pattern, double scale, Point3d origin)
    {
        if (Hatch.CreateFromBrep(face, 0, pattern.Index, RhinoMath.ToRadians(hatch.Rotation), hatch.Scale * scale, origin) is not { } made)
        {
            return [];
        }
        if (pattern.IsSolid)
        {
            return [made];
        }
        GeometryBase[] lines = made.Explode() ?? [];
        return lines.Length is > 0 and <= MostLines ? lines : [made];
    }

    /// <summary>The colour that a style gives its hatch, or null for that of the object.</summary>
    public static System.Drawing.Color? Colour(SpaceHatch hatch) =>
        hatch.Colour is { } text ? System.Drawing.ColorTranslator.FromHtml(text) : null;

    private static HatchPattern[] Defaults =>
    [
        HatchPattern.Defaults.Solid, HatchPattern.Defaults.Hatch1, HatchPattern.Defaults.Hatch2, HatchPattern.Defaults.Hatch3,
        HatchPattern.Defaults.Dash, HatchPattern.Defaults.Grid, HatchPattern.Defaults.Grid60, HatchPattern.Defaults.Plus,
        HatchPattern.Defaults.Squares,
    ];

    private static Rectangle3d? Around(GeometryBase[] letters, double height)
    {
        BoundingBox box = BoundingBox.Empty;
        foreach (GeometryBase letter in letters)
        {
            box.Union(letter.GetBoundingBox(true));
        }
        if (!box.IsValid)
        {
            return null;
        }
        Vector3d more = new(height * Margin, height * Margin, 0);
        return new Rectangle3d(Plane.WorldXY, box.Min - more, box.Max + more);
    }

    private static Brep[] Without(Brep face, Brep hole, double tolerance)
    {
        // Rhino answers nothing both when all is taken away and when the two do not touch.
        Brep[] rest = Brep.CreatePlanarDifference(face, hole, Plane.WorldXY, tolerance) ?? [];
        return rest.Length > 0 || Brep.CreatePlanarIntersection(face, hole, Plane.WorldXY, tolerance) is { Length: > 0 } ? rest : [face];
    }
}
