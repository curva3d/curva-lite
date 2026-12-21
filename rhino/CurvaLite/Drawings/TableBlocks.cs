using System.Drawing;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// A table in the model or on a layout: an ordinary block of lines and filled letters, with the table and its scale on it.
/// Its insertion point is its top left corner. It is what the table was when it was made, until <c>UpdateTables</c>.
/// </summary>
/// <param name="Table">The table it shows.</param>
/// <param name="Scale">How many times larger than on paper it is: 1 on a layout, 100 for 1:100 in the model.</param>
internal sealed record PlacedTable(InstanceObject Block, Guid Table, double Scale)
{
    private const string Key = "CurvaLitePlacedTable";

    public static PlacedTable? Find(RhinoDoc doc, Guid id) => Of(doc.Objects.FindId(id));

    public static PlacedTable? Of(RhinoObject? item)
    {
        if (item is not InstanceObject { IsDeleted: false, IsReference: false } block || block.Attributes.IsInstanceDefinitionObject
            || block.Attributes.GetUserString(Key) is not { Length: > 0 } text)
        {
            return null;
        }
        try
        {
            JsonObject record = JsonNode.Parse(text)!.AsObject();
            return new PlacedTable(block, Guid.Parse(record["table"]!.GetValue<string>()), record["scale"]!.GetValue<double>());
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NullReferenceException or FormatException)
        {
            // Damaged data: the block stays an ordinary block.
            return null;
        }
    }

    /// <summary>All tables in the document, in the model and on layouts.</summary>
    public static PlacedTable[] All(RhinoDoc doc) => [.. doc.Objects.GetObjectList(new ObjectEnumeratorSettings
    {
        ObjectTypeFilter = ObjectType.InstanceReference,
        HiddenObjects = true,
        LockedObjects = true,
        ReferenceObjects = false,
    }).Select(Of).OfType<PlacedTable>()];

    /// <summary>Its corner.</summary>
    public Point3d Corner => Block.InstanceXform * Point3d.Origin;

    public static void Write(ObjectAttributes attributes, Guid table, double scale) => attributes.SetUserString(
        Key, new JsonObject { ["table"] = table.ToString(), ["scale"] = scale }.ToJsonString());
}

/// <summary>Makes and remakes the blocks of tables.</summary>
internal static class TableBlocks
{
    /// <summary>The space around a text in a cell, in text heights.</summary>
    private const double Margin = 0.5;

    /// <summary>How many document units a millimetre on paper is, at a scale, in the model or on a layout.</summary>
    public static double Millimetre(RhinoDoc doc, bool onLayout, double scale) =>
        RhinoMath.UnitScale(UnitSystem.Millimeters, onLayout ? doc.PageUnitSystem : doc.ModelUnitSystem) * scale;

    /// <summary>The block of a table at a place.</summary>
    /// <param name="space">Where it goes: the model, or a layout.</param>
    public static Guid Add(RhinoDoc doc, TableContent content, Guid table, double scale, Point3d corner, ActiveSpace space, Guid layout)
    {
        using ObjectAttributes attributes = doc.CreateDefaultAttributes();
        PlacedTable.Write(attributes, table, scale);
        attributes.Space = space;
        if (space == ActiveSpace.PageSpace)
        {
            attributes.ViewportId = layout;
        }
        bool onLayout = space == ActiveSpace.PageSpace;
        int definition = Define(doc, content, Millimetre(doc, onLayout, scale), attributes.LayerIndex);
        Guid made = doc.Objects.AddInstanceObject(definition, Transform.Translation(new Vector3d(corner)), attributes);
        return made != Guid.Empty ? made : throw new CoreException("Rhino could not add the table.");
    }

    /// <summary>Make a table again from what it shows now. Its place stays.</summary>
    public static void Replace(RhinoDoc doc, PlacedTable old, TableContent content)
    {
        (Guid id, Guid before) = (old.Block.Id, old.Block.InstanceDefinition.Id);
        bool onLayout = old.Block.Attributes.Space == ActiveSpace.PageSpace;
        int definition = Define(doc, content, Millimetre(doc, onLayout, old.Scale), old.Block.Attributes.LayerIndex);
        doc.Objects.Replace(id, new InstanceReferenceGeometry(doc.InstanceDefinitions[definition].Id, old.Block.InstanceXform), true);
        new Definitions(doc).DeleteUnused([before]);
    }

    /// <summary>The lines and the letters of a table with its corner at the origin, to show where it would go.</summary>
    public static (Line[] Lines, IReadOnlyList<GeometryBase> Letters) Shown(RhinoDoc doc, TableContent content, double millimetre)
    {
        Layout layout = Measure(doc, content, millimetre);
        return ([.. layout.Lines, .. layout.Heavy], layout.Letters);
    }

    /// <summary>The cells, their sizes and their letters, with the top left corner at the origin.</summary>
    private sealed record Layout(Line[] Lines, List<GeometryBase> Letters, Line[] Heavy);

    private static Layout Measure(RhinoDoc doc, TableContent content, double millimetre)
    {
        AnnotationLook? noted = AnnotationLook.Of(doc, content.AnnotationStyle);
        double height = (noted is null ? content.TextHeight : noted.Height * 1000) * millimetre;
        string[][] lines = [content.Titles, .. content.Rows.Select(r => r.Cells), .. content.Total is { } total ? [total] : Array.Empty<string[]>()];
        int columns = content.Titles.Length;
        GeometryBase[][][] letters = [.. lines.Select(line => line.Select(text => Letters(doc, text, height, noted?.Font ?? content.Font)).ToArray())];
        double[] widths = [.. Enumerable.Range(0, columns).Select(c => letters.Max(line => c < line.Length ? Width(line[c]) : 0) + (2 * Margin * height))];
        double rowHeight = height * 2;
        double[] lefts = [0, .. widths.Select((_, i) => widths.Take(i + 1).Sum())];
        double width = lefts[^1];
        List<Line> rules = [];
        for (int r = 0; r <= lines.Length; r++)
        {
            rules.Add(new Line(new Point3d(0, -r * rowHeight, 0), new Point3d(width, -r * rowHeight, 0)));
        }
        foreach (double x in lefts)
        {
            rules.Add(new Line(new Point3d(x, 0, 0), new Point3d(x, -lines.Length * rowHeight, 0)));
        }
        List<GeometryBase> placed = [];
        for (int r = 0; r < letters.Length; r++)
        {
            for (int c = 0; c < Math.Min(columns, letters[r].Length); c++)
            {
                Vector3d to = new(lefts[c] + (Margin * height), -(r + 0.5) * rowHeight, 0);
                foreach (GeometryBase letter in letters[r][c])
                {
                    letter.Translate(to);
                    placed.Add(letter);
                }
            }
        }
        return new Layout([.. rules], placed, Borders(content, lefts, rowHeight, lines.Length));
    }

    /// <summary>The heavier border around the cell with the total of the columns that ask for it.</summary>
    private static Line[] Borders(TableContent content, double[] lefts, double rowHeight, int rowCount)
    {
        if (content.Total is null || content.TotalBorders is not { Length: > 0 } wanted)
        {
            return [];
        }
        double top = -(rowCount - 1) * rowHeight, bottom = -rowCount * rowHeight;
        List<Line> edges = [];
        for (int c = 0; c < Math.Min(wanted.Length, lefts.Length - 1); c++)
        {
            if (wanted[c])
            {
                Point3d a = new(lefts[c], top, 0), b = new(lefts[c + 1], top, 0), d = new(lefts[c + 1], bottom, 0), e = new(lefts[c], bottom, 0);
                edges.AddRange([new Line(a, b), new Line(b, d), new Line(d, e), new Line(e, a)]);
            }
        }
        return [.. edges];
    }

    /// <summary>The letters of a text that starts at the origin, with its middle on the x axis.</summary>
    private static GeometryBase[] Letters(RhinoDoc doc, string text, double height, string? font) => text.Trim().Length == 0 ? []
        : FilledText.Of(doc, LevelText.Make(text.Replace('\n', ' '), Plane.WorldXY, height, TextJustification.MiddleLeft, font));

    private static double Width(GeometryBase[] letters)
    {
        BoundingBox box = BoundingBox.Empty;
        foreach (GeometryBase letter in letters)
        {
            box.Union(letter.GetBoundingBox(true));
        }
        return box.IsValid ? box.Max.X - Math.Min(0, box.Min.X) : 0;
    }

    private static int Define(RhinoDoc doc, TableContent content, double millimetre, int layer)
    {
        Layout layout = Measure(doc, content, millimetre);
        Color colour = ColorTranslator.FromHtml(content.LineColour);
        Shape shape = new(ObjectKind.Table, [], 0, 1) { Looks = content.Looks };
        PartLooks looks = new(doc);
        looks.MakeLayers(shape);
        ObjectAttributes Styled(ObjectAttributes look)
        {
            looks.Apply(look, shape, layer);
            return look;
        }
        List<(GeometryBase Part, ObjectAttributes Look)> parts = [];
        foreach (Line line in layout.Lines)
        {
            parts.Add((new LineCurve(line), Styled(Look(layer, colour, 0.18))));
        }
        foreach (Line line in layout.Heavy)
        {
            parts.Add((new LineCurve(line), Styled(Look(layer, colour, 0.5))));
        }
        foreach (GeometryBase letter in layout.Letters)
        {
            parts.Add((letter, Styled(Look(layer, null, 0.13))));
        }
        string name = $"{Definitions.DrawingName()} table";
        int made = Definitions.Add(doc, name, parts.Select(p => p.Part), [.. parts.Select(p => p.Look)]);
        return made >= 0 ? made : throw new CoreException("Rhino could not make a block for the table.");
    }

    /// <summary>Parts are on the layer of the table, because Rhino hides a block when the layer of its parts is off.</summary>
    private static ObjectAttributes Look(int layer, Color? colour, double weight) => new()
    {
        LayerIndex = layer,
        ColorSource = colour is not null ? ObjectColorSource.ColorFromObject : ObjectColorSource.ColorFromParent,
        ObjectColor = colour ?? Color.Black,
        PlotColorSource = colour is not null ? ObjectPlotColorSource.PlotColorFromObject : ObjectPlotColorSource.PlotColorFromParent,
        PlotColor = colour ?? Color.Black,
        PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromObject,
        PlotWeight = weight,
    };

    /// <summary>The scale of a table as the user writes it: 1:100.</summary>
    public static string ScaleText(double scale) => $"1:{scale.ToString("0.###", CultureInfo.CurrentCulture)}";
}
