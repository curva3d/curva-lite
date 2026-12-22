using System.Drawing;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// Writes drawings to the document. A drawing is an ordinary block with ordinary lines and fills, which say
/// themselves how heavy they print, so it also shows and prints where Curva Lite is not installed.
/// </summary>
internal static class DrawingBlocks
{
    /// <summary>The height of the title and the space around it, in metres.</summary>
    private const double TitleHeight = 0.25;

    private static readonly Color Grey = Color.FromArgb(200, 200, 200);

    /// <param name="doc">The document.</param>
    /// <param name="record">What to save.</param>
    /// <param name="parts">Its lines and fills.</param>
    /// <param name="place">Where it goes.</param>
    /// <param name="layer">Its layer, or null for the current one.</param>
    public static Guid Add(RhinoDoc doc, JsonElement record, IEnumerable<DrawnPart> parts, Transform place, int? layer = null)
    {
        using ObjectAttributes attributes = doc.CreateDefaultAttributes();
        attributes.LayerIndex = layer ?? attributes.LayerIndex;
        DrawingRecord.Write(attributes, record, Units.Of(doc));
        Guid made = doc.Objects.AddInstanceObject(Define(doc, record, parts, attributes.LayerIndex), place, attributes);
        return made != Guid.Empty ? made : throw new CoreException("Rhino could not add the drawing.");
    }

    public static void Replace(RhinoDoc doc, PlacedDrawing old, JsonElement record, IEnumerable<DrawnPart> parts, Transform place)
    {
        (Guid id, Guid before) = (old.Block.Id, old.Block.InstanceDefinition.Id);
        int definition = Define(doc, record, parts, old.Block.Attributes.LayerIndex);
        doc.Objects.Replace(id, new InstanceReferenceGeometry(doc.InstanceDefinitions[definition].Id, place), true);
        RhinoObject made = doc.Objects.FindId(id);
        using ObjectAttributes attributes = made.Attributes.Duplicate();
        DrawingRecord.Write(attributes, record, Units.Of(doc));
        doc.Objects.ModifyAttributes(made, attributes, true);
        new Definitions(doc).DeleteUnused([before]);
    }

    /// <summary>The lines and fills that a drawing has now, in the unit of now and without its title and edge.</summary>
    public static DrawnPart[] Parts(RhinoDoc doc, PlacedDrawing drawing)
    {
        Transform larger = Transform.Scale(Point3d.Origin, drawing.Size);
        List<DrawnPart> found = [];
        foreach (RhinoObject part in drawing.Block.InstanceDefinition.GetObjects())
        {
            if (Enum.TryParse(part.Attributes.Name, out PartKind kind) && kind is not (PartKind.Title or PartKind.Boundary))
            {
                GeometryBase copy = part.Geometry.Duplicate();
                copy.Transform(larger);
                (copy as Hatch)?.ScalePattern(larger);
                GeometryBase[] now = [copy];
                // Older drawings have real texts.
                if ((part.Geometry, copy) is (TextEntity old, TextEntity text))
                {
                    text.TextHeight = old.TextHeight * drawing.Size;
                    now = FilledText.Of(doc, text);
                }
                double width = part.Attributes.PlotWeight;
                found.AddRange(now.Select(g => new DrawnPart(kind, g, ColourOf(part.Attributes), width == Weight(kind) ? null : width)));
            }
        }
        return [.. found];
    }

    private static Color? ColourOf(ObjectAttributes of) => of.ColorSource == ObjectColorSource.ColorFromObject ? of.ObjectColor : null;

    private static int Define(RhinoDoc doc, JsonElement record, IEnumerable<DrawnPart> lines, int layer)
    {
        double unit = Units.Of(doc).Scale;
        DrawingLook? look = DrawingLook.Of(record);
        DrawnPart[] parts = [.. lines, .. Around(doc, [.. lines], record, unit, look)];
        parts = [.. parts.Where(p => look?.Shows(p.Kind) ?? true)];
        if (parts.Length == 0)
        {
            // Nothing is seen and the title is empty. A point keeps the drawing visible.
            parts = [new DrawnPart(PartKind.Boundary, new Rhino.Geometry.Point(Point3d.Origin))];
        }
        string name = Definitions.DrawingName();
        int made = Definitions.Add(
            doc, name, parts.Select(p => p.Geometry), [.. parts.Select(p => Attributes(doc, p, layer, look))]);
        return made >= 0 ? made : throw new CoreException("Rhino could not make a block for the drawing.");
    }

    /// <summary>The edge of the area, and the title under it.</summary>
    private static IEnumerable<DrawnPart> Around(RhinoDoc doc, DrawnPart[] lines, JsonElement record, double unit, DrawingLook? look)
    {
        JsonElement settings = record.GetProperty("settings");
        double scale = settings.TryGetProperty("scale", out JsonElement sized) ? sized.GetDouble() : 1;
        double bottom = 0, left = 0, right = 0;
        if (record.GetProperty("area") is { ValueKind: JsonValueKind.Array } area)
        {
            (double width, double height) = DrawingRecord.Size(area, unit * scale);
            right = width;
            if (settings.GetProperty("show_boundary").GetBoolean())
            {
                yield return new DrawnPart(PartKind.Boundary, Edge(record, area, unit * scale, width, height));
            }
        }
        else if (lines.Length > 0)
        {
            bottom = lines.Min(p => p.Geometry.GetBoundingBox(true).Min.Y);
            left = lines.Min(p => p.Geometry.GetBoundingBox(true).Min.X);
            right = lines.Max(p => p.Geometry.GetBoundingBox(true).Max.X);
        }
        if (settings.GetProperty("title").GetString()?.Trim() is { Length: > 0 } title)
        {
            double height = (look?.TextHeight ?? TitleHeight) * unit;
            double alignment = look?.Alignment ?? 0;
            // The title can lie elsewhere than under the drawing: a distance in metres of the drawing, which its control point sets.
            (double dx, double dy) = settings.TryGetProperty("title_offset", out JsonElement moved) && moved.ValueKind == JsonValueKind.Array
                ? (moved[0].GetDouble() * unit, moved[1].GetDouble() * unit) : (0, 0);
            Plane under = new(new Point3d(left + ((right - left) * alignment) + dx, bottom - height + dy, 0), Vector3d.ZAxis);
            TextJustification justify = alignment switch { 0 => TextJustification.TopLeft, 1 => TextJustification.TopRight, _ => TextJustification.TopCenter };
            TextEntity text = LevelText.Make(TitleFields.Fill(doc, title, settings, record.GetProperty("kind").GetString() == "plan" ? "plan drawing" : "section drawing"), under, height, justify);
            foreach (GeometryBase letter in FilledText.Of(doc, text))
            {
                yield return new DrawnPart(PartKind.Title, letter);
            }
        }
    }

    /// <summary>The edge of the area: a rectangle, or the curve that the area came from.</summary>
    private static Curve Edge(JsonElement record, JsonElement area, double unit, double width, double height)
    {
        if (record.TryGetProperty("outline", out JsonElement outline) && outline.ValueKind == JsonValueKind.Array && outline.GetArrayLength() > 2)
        {
            (double x, double y) = (area[0][0].GetDouble(), area[0][1].GetDouble());
            List<Point3d> points = [.. outline.EnumerateArray().Select(p => new Point3d((p[0].GetDouble() - x) * unit, (p[1].GetDouble() - y) * unit, 0))];
            points.Add(points[0]);
            return new PolylineCurve(points);
        }
        return new Rectangle3d(Plane.WorldXY, width, height).ToNurbsCurve();
    }

    /// <summary>
    /// Parts have the colour of the drawing, but their own weight. They are on its layer, because Rhino hides a block
    /// when the layer of its parts is off.
    /// </summary>
    private static ObjectAttributes Attributes(RhinoDoc doc, DrawnPart part, int layer, DrawingLook? look)
    {
        PartKind kind = part.Kind;
        Color? own = part.Colour ?? (kind == PartKind.Fill ? Grey : null);
        ObjectAttributes made = new()
        {
            Name = kind.ToString(),
            LayerIndex = layer,
            ColorSource = own is not null ? ObjectColorSource.ColorFromObject : ObjectColorSource.ColorFromParent,
            ObjectColor = own ?? Color.Black,
            PlotColorSource = own is not null ? ObjectPlotColorSource.PlotColorFromObject : ObjectPlotColorSource.PlotColorFromParent,
            PlotColor = own ?? Color.Black,
            LinetypeSource = ObjectLinetypeSource.LinetypeFromParent,
            PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromObject,
            PlotWeight = part.Width ?? Weight(kind),
            DisplayOrder = kind switch { PartKind.SpaceHatch => -2, PartKind.Fill => -1, _ => 0 },
        };
        int? linetype = kind switch
        {
            PartKind.Above or PartKind.GuideLine => LinetypeOf(doc, "DashDot", 8, 2, 0.5, 2),
            PartKind.StepsAbove or PartKind.OutlineAbove => LinetypeOf(doc, "Dashed", 3, 1.5),
            _ => null,
        };
        if (linetype is { } index)
        {
            (made.LinetypeSource, made.LinetypeIndex) = (ObjectLinetypeSource.LinetypeFromObject, index);
        }
        look?.Apply(doc, made, kind);
        if (kind is PartKind.Above or PartKind.StepsAbove or PartKind.OutlineAbove)
        {
            LookAbove(doc, made);
        }
        return made;
    }

    /// <summary>Give a line above the cut what the file says about those.</summary>
    private static void LookAbove(RhinoDoc doc, ObjectAttributes made)
    {
        OverheadLook look = OverheadLook.Of(doc);
        if (look.OnScreen is { } colour)
        {
            (made.ColorSource, made.ObjectColor) = (ObjectColorSource.ColorFromObject, colour);
        }
        if (look.OnPaper is { } print)
        {
            (made.PlotColorSource, made.PlotColor) = (ObjectPlotColorSource.PlotColorFromObject, print);
        }
        if (look.LineTypeIndex(doc) is { } line)
        {
            made.LinetypeIndex = line;
        }
        made.PlotWeight = look.PrintWidth ?? made.PlotWeight;
    }

    /// <summary>The linetype for what is above the cut. Rhino's templates have one with this name, and else it is made.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="name">Its name.</param>
    /// <param name="lengths">A dash and a gap, and then the next ones, in millimetres on paper.</param>
    private static int LinetypeOf(RhinoDoc doc, string name, params double[] lengths)
    {
        // FindName answers the continuous one when there is none with this name.
        if (doc.Linetypes.Find(name) is >= 0 and int known)
        {
            return known;
        }
        Linetype made = new() { Name = name };
        for (int i = 0; i < lengths.Length; i++)
        {
            made.AppendSegment(lengths[i], i % 2 == 0);
        }
        return doc.Linetypes.Add(made);
    }

    /// <summary>In millimetres on paper.</summary>
    internal static double Weight(PartKind kind) => kind switch
    {
        PartKind.Cut => 0.5,
        PartKind.Symbol or PartKind.Above or PartKind.StepsAbove or PartKind.OutlineAbove or PartKind.Number or PartKind.SpaceLabel or PartKind.SpaceOutline or PartKind.SpaceBorder or PartKind.TagFrame or PartKind.TagLabel or PartKind.GuideFrame or PartKind.GuideLabel or PartKind.DimensionText or PartKind.Boundary or PartKind.Title => 0.18,
        _ => 0.13,
    };
}
