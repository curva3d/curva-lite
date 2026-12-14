using System.Drawing;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// Writes drawings to the document. A drawing is an ordinary block with ordinary lines, fills and text, which say
/// themselves how heavy they print, so it also shows and prints where Curva Lite is not installed.
/// </summary>
internal static class DrawingBlocks
{
    /// <summary>The height of the title and the space around it, in metres.</summary>
    private const double TitleHeight = 0.25;

    private static readonly Color Grey = Color.FromArgb(200, 200, 200);

    public static Guid Add(RhinoDoc doc, JsonElement record, IEnumerable<DrawnPart> parts, Transform place)
    {
        ObjectAttributes attributes = doc.CreateDefaultAttributes();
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
        ObjectAttributes attributes = made.Attributes.Duplicate();
        DrawingRecord.Write(attributes, record, Units.Of(doc));
        doc.Objects.ModifyAttributes(made, attributes, true);
        new Definitions(doc).DeleteUnused([before]);
    }

    /// <summary>The lines and fills that a drawing has now, in the unit of now and without its title and edge.</summary>
    public static DrawnPart[] Parts(PlacedDrawing drawing)
    {
        Transform larger = Transform.Scale(Point3d.Origin, drawing.Size);
        List<DrawnPart> found = [];
        foreach (RhinoObject part in drawing.Block.InstanceDefinition.GetObjects())
        {
            if (Enum.TryParse(part.Attributes.Name, out PartKind kind) && kind is not (PartKind.Title or PartKind.Boundary))
            {
                GeometryBase copy = part.Geometry.Duplicate();
                copy.Transform(larger);
                found.Add(new DrawnPart(kind, copy));
            }
        }
        return [.. found];
    }

    private static int Define(RhinoDoc doc, JsonElement record, IEnumerable<DrawnPart> lines, int layer)
    {
        double unit = Units.Of(doc).Scale;
        DrawnPart[] parts = [.. lines, .. Around([.. lines], record, unit)];
        if (parts.Length == 0)
        {
            // Nothing is seen and the title is empty. A point keeps the drawing visible.
            parts = [new DrawnPart(PartKind.Boundary, new Rhino.Geometry.Point(Point3d.Origin))];
        }
        string name = Definitions.DrawingName();
        int made = doc.InstanceDefinitions.Add(
            name, "", Point3d.Origin, parts.Select(p => p.Geometry), parts.Select(p => Attributes(doc, p.Kind, layer)));
        return made >= 0 ? made : throw new CoreException("Rhino could not make a block for the drawing.");
    }

    /// <summary>The edge of the area, and the title under it.</summary>
    private static IEnumerable<DrawnPart> Around(DrawnPart[] lines, JsonElement record, double unit)
    {
        JsonElement settings = record.GetProperty("settings");
        double bottom = 0;
        if (record.GetProperty("area") is { ValueKind: JsonValueKind.Array } area)
        {
            (double width, double height) = DrawingRecord.Size(area, unit);
            if (settings.GetProperty("show_boundary").GetBoolean())
            {
                Rectangle3d edge = new(Plane.WorldXY, width, height);
                yield return new DrawnPart(PartKind.Boundary, edge.ToNurbsCurve());
            }
        }
        else if (lines.Length > 0)
        {
            bottom = lines.Min(p => p.Geometry.GetBoundingBox(true).Min.Y);
        }
        if (settings.GetProperty("title").GetString()?.Trim() is { Length: > 0 } title)
        {
            yield return new DrawnPart(PartKind.Title, new TextEntity
            {
                Plane = new Plane(new Point3d(0, bottom - (TitleHeight * unit), 0), Vector3d.ZAxis),
                PlainText = title,
                Font = new Rhino.DocObjects.Font("Arial"),
                Justification = TextJustification.TopLeft,
                TextHeight = TitleHeight * unit,
                // A template can enlarge all texts. This one belongs with its drawing.
                DimensionScale = 1,
            });
        }
    }

    /// <summary>
    /// Parts have the colour of the drawing, but their own weight. They are on its layer, because Rhino hides a block
    /// when the layer of its parts is off.
    /// </summary>
    private static ObjectAttributes Attributes(RhinoDoc doc, PartKind kind, int layer)
    {
        bool isFill = kind == PartKind.Fill;
        ObjectAttributes made = new()
        {
            Name = kind.ToString(),
            LayerIndex = layer,
            ColorSource = isFill ? ObjectColorSource.ColorFromObject : ObjectColorSource.ColorFromParent,
            ObjectColor = isFill ? Grey : Color.Black,
            PlotColorSource = isFill ? ObjectPlotColorSource.PlotColorFromObject : ObjectPlotColorSource.PlotColorFromParent,
            PlotColor = isFill ? Grey : Color.Black,
            LinetypeSource = ObjectLinetypeSource.LinetypeFromParent,
            PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromObject,
            PlotWeight = Weight(kind),
            DisplayOrder = isFill ? -1 : 0,
        };
        if (kind == PartKind.Above)
        {
            (made.LinetypeSource, made.LinetypeIndex) = (ObjectLinetypeSource.LinetypeFromObject, DashDot(doc));
        }
        return made;
    }

    /// <summary>The linetype for what is above the cut. Rhino's templates have one with this name, and else it is made.</summary>
    private static int DashDot(RhinoDoc doc)
    {
        const string Name = "DashDot";
        // FindName answers the continuous one when there is none with this name.
        if (doc.Linetypes.Find(Name) is >= 0 and int known)
        {
            return known;
        }
        Linetype made = new() { Name = Name };
        foreach ((double length, bool isSolid) in new[] { (8.0, true), (2, false), (0.5, true), (2, false) })
        {
            made.AppendSegment(length, isSolid);
        }
        return doc.Linetypes.Add(made);
    }

    /// <summary>In millimetres on paper.</summary>
    internal static double Weight(PartKind kind) => kind switch
    {
        PartKind.Cut => 0.5,
        PartKind.Symbol or PartKind.Above or PartKind.Boundary or PartKind.Title => 0.18,
        _ => 0.13,
    };
}
