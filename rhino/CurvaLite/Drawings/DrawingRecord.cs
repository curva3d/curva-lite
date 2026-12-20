using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>
/// The core's record of a plan or section drawing, as it is saved on its block. Nothing else keeps it, so Rhino's own
/// copying, undo and saving are enough. Where the drawing lies is the place of the block.
/// </summary>
/// <param name="Text">The record.</param>
/// <param name="Unit">How many units were in a metre when it was written, when that is known.</param>
internal sealed record DrawingRecord(string Text, double? Unit)
{
    private const string Key = "CurvaLiteDrawing";
    private const string UnitKey = "CurvaLiteUnit";

    /// <summary>What it is, as the core says: <c>plan</c>, <c>section</c> or <c>opening_elevation</c>.</summary>
    public string Kind => Node()["kind"]?.GetValue<string>() ?? "";

    /// <summary>Whether it is a floor plan.</summary>
    public bool IsPlan => Kind == "plan";

    /// <summary>Whether it is an opening elevation.</summary>
    public bool IsElevation => Kind == "opening_elevation";

    public JsonObject Settings() => Node()["settings"]?.DeepClone().AsObject() ?? [];

    public string Title => Settings()["title"]?.GetValue<string>() ?? "";

    /// <summary>How many times larger than the model it is shown: 1 is true size.</summary>
    public double Scale => Settings()["scale"]?.GetValue<double>() ?? 1;

    /// <summary>The record on a block in the model, or null when it is no drawing.</summary>
    public static DrawingRecord? Read(RhinoObject? item)
    {
        if (item is not InstanceObject || item.Attributes.GetUserString(Key) is not { Length: > 0 } text)
        {
            return null;
        }
        try
        {
            _ = JsonNode.Parse(text)!.AsObject();
            return new DrawingRecord(text, ObjectRecord.ReadUnit(item));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NullReferenceException)
        {
            // Damaged data: the block stays an ordinary block.
            return null;
        }
    }

    public static void Write(ObjectAttributes attributes, JsonElement record, Units units)
    {
        attributes.SetUserString(Key, record.GetRawText());
        attributes.SetUserString(UnitKey, units.Scale.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>The width and height of the area of a plan, in the unit that its block was made in. Null for a section.</summary>
    public (double Width, double Height)? Size(double unit)
    {
        using JsonDocument record = JsonDocument.Parse(Text);
        return record.RootElement.TryGetProperty("area", out JsonElement area) && area.ValueKind == JsonValueKind.Array
            ? Size(area, (Unit ?? unit) * Scale) : null;
    }

    /// <summary>The width and height of an area: its lowest corner comes first.</summary>
    public static (double Width, double Height) Size(JsonElement area, double unit)
    {
        double Along(int axis) => (area[1][axis].GetDouble() - area[0][axis].GetDouble()) * unit;
        return (Along(0), Along(1));
    }

    private JsonObject Node
() => JsonNode.Parse(Text)!.AsObject();
}

/// <summary>A drawing in the document, with what its place says about the unit of the file.</summary>
internal sealed record PlacedDrawing(InstanceObject Block, DrawingRecord Record)
{
    private Units Units => Units.Of(Block.Document);

    /// <summary>How many times larger another unit made it than its record says.</summary>
    public double Factor => Units.FromUnit(Block.InstanceXform, Record.Unit).Factor;

    /// <summary>Its place for a drawing that is made in the unit of now.</summary>
    public Transform Place => Units.WithoutUnitChange(Block.InstanceXform, Record.Unit);

    /// <summary>How many times larger Rhino made it because the file got another unit.</summary>
    public double Size => Units.FromUnit(Block.InstanceXform, Record.Unit).Size;

    /// <summary>How many metres a length in its block is.</summary>
    public double Metre => Size / Units.Scale / Record.Scale;

    public static PlacedDrawing? Find(Rhino.RhinoDoc doc, Guid id) => Of(doc.Objects.FindId(id));

    public static PlacedDrawing? Of(RhinoObject? item) =>
        item is InstanceObject { IsDeleted: false, IsReference: false } block && !block.Attributes.IsInstanceDefinitionObject
        && DrawingRecord.Read(block) is { } record ? new PlacedDrawing(block, record) : null;

    /// <summary>The corners of the area of a plan, anticlockwise from the first. A section has none.</summary>
    public Point3d[] Corners()
    {
        if (Record.Size(Units.Scale) is not { } size)
        {
            return [];
        }
        Transform place = Block.InstanceXform;
        return [.. new Point3d[] { new(0, 0, 0), new(size.Width, 0, 0), new(size.Width, size.Height, 0), new(0, size.Height, 0) }
            .Select(p => place * p)];
    }

    /// <summary>The plane that it lies in.</summary>
    public Plane Plane()
    {
        Transform place = Block.InstanceXform;
        return new Plane(place * Point3d.Origin, place * Vector3d.XAxis, place * Vector3d.YAxis);
    }
}
