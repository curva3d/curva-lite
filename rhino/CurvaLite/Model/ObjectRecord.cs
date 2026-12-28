using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>What a Curva Lite object is.</summary>
internal enum ObjectKind
{
    Wall,
    Door,

    /// <summary>A plain hole in a wall. To the core it is a door without a frame and a leaf.</summary>
    Opening,

    /// <summary>To the core it is a door with a style of its own.</summary>
    Window,
    Slab,

    /// <summary>A shed, gable or hip roof over a rectangle: sloping layers like those of a slab.</summary>
    Roof,
    Column,
    Beam,
    Stair,
    Railing,
    CurtainWall,

    /// <summary>A room or an area: a hatch over its floor and a label.</summary>
    Space,

    /// <summary>A label beside another object that shows something about it.</summary>
    Tag,

    /// <summary>A section line: a line in plan that stands for an upright cut.</summary>
    Section,

    /// <summary>A line with a label, such as a structural axis. What lies on it moves with it.</summary>
    Guide,

    /// <summary>A list of objects with their values. It has no block of its own: its styles are why it is a kind.</summary>
    Table,

    /// <summary>A chair, a table, a bed: a block of the file with the settings of an object.</summary>
    Furniture,

    /// <summary>A tree, a person, a car: anything else that has no kind of its own, drawn like furniture.</summary>
    Element,

    /// <summary>A symbol of the plan from a block of the file, such as a north arrow.</summary>
    Annotation,
    /// <summary>An outline of the user that columns and beams take as their profile. It has no objects: its styles are why it is a kind.</summary>
    OwnProfile,

    /// <summary>A drawing of a door or a window from the front. It has no record of its own: its styles are why it is a kind.</summary>
    OpeningElevation,
}

/// <summary>
/// The core's record of an object, as it is saved on its block. It is a user string, so Rhino keeps it
/// through save, copy, paste and undo, also when Curva Lite is not installed.
/// </summary>
internal sealed record ObjectRecord(ObjectKind Kind, Guid Id, string Text)
{
    /// <summary>All kinds together, for a message.</summary>
    public const string Everything = "walls, doors, openings, windows, slabs, roofs, columns, beams, stairs, railings, curtain walls, spaces, tags, section lines, guides, furniture, elements and annotations";

    private const string UnitKey = "CurvaLiteUnit";

    private static readonly ObjectKind[] Kinds = [.. Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.Table or ObjectKind.OpeningElevation or ObjectKind.OwnProfile))];

    public static ObjectRecord From(ObjectKind kind, JsonElement record) =>
        new(kind, record.GetProperty("id").GetGuid(), record.GetRawText());

    /// <summary>The record of something that is put in a wall, which says itself what it is.</summary>
    public static ObjectRecord FromDoor(JsonElement record) =>
        From(record.TryGetProperty("kind", out JsonElement kind) ? kind.GetString() switch
        {
            "opening" => ObjectKind.Opening,
            "window" => ObjectKind.Window,
            _ => ObjectKind.Door,
        } : ObjectKind.Door, record);

    /// <summary>The record of a column or a beam, which says itself what it is.</summary>
    public static ObjectRecord FromMember(JsonElement record) =>
        From(record.GetProperty("kind").GetString() == "column" ? ObjectKind.Column : ObjectKind.Beam, record);

    /// <summary>The record on a block in the model, or null when it is not one of ours.</summary>
    public static ObjectRecord? Read(RhinoObject? item)
    {
        if (item is not InstanceObject || item.IsReference || item.Attributes.IsInstanceDefinitionObject)
        {
            return null;
        }
        return Kinds.Select(kind => Read(item.Attributes, kind)).FirstOrDefault(r => r is not null);
    }

    /// <summary>
    /// The unit that a file had when a record was written, as units in a metre. Records are in metres, so
    /// when the file's unit changed since then and its numbers stayed, the real sizes are others.
    /// </summary>
    public static double? ReadUnit(RhinoObject? item) =>
        double.TryParse(item?.Attributes.GetUserString(UnitKey), NumberStyles.Float, CultureInfo.InvariantCulture, out double unit)
        && double.IsFinite(unit) && unit > 0 ? unit : null;

    public void Write(ObjectAttributes attributes, Units units)
    {
        attributes.SetUserString(Key(Kind), Text);
        attributes.SetUserString(UnitKey, units.Scale.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>Make a block an ordinary one.</summary>
    public static void Remove(ObjectAttributes attributes)
    {
        foreach (ObjectKind kind in Kinds)
        {
            attributes.DeleteUserString(Key(kind));
        }
        attributes.DeleteUserString(UnitKey);
    }

    /// <summary>How many times larger it is than its shape.</summary>
    public double Scale() => Node()["scale"]?.GetValue<double>() ?? 1;

    /// <summary>The version of Curva Lite's data that it needs. Records from before there were versions have none.</summary>
    public int Version() => Node()["version"]?.GetValue<int>() ?? 1;

    /// <summary>The settings, to change or show.</summary>
    public JsonObject Settings() => Node()["settings"]?.AsObject().DeepClone().AsObject() ?? [];

    /// <summary>The object that this one belongs to: the wall a door is in, or what a tag is about.</summary>
    public Guid? Host() => (Kind == ObjectKind.Tag ? Node()["element"] : Node()["host"]?["wall"])?.GetValue<string>() is { } id ? Guid.Parse(id) : null;

    /// <summary>The curtain wall that a door, opening or window lies in, if it does.</summary>
    public Guid? CurtainHost() => Node()["curtain"]?["curtain_wall"]?.GetValue<string>() is { } id ? Guid.Parse(id) : null;

    /// <summary>The slab an opening lies in, if it does.</summary>
    public Guid? SlabHost() => (Node()["slab"]?["slab"] ?? Node()["roof"]?["roof"])?.GetValue<string>() is { } id ? Guid.Parse(id) : null;

    /// <summary>Whether a space fills the room around a point. Otherwise the user gave its outline.</summary>
    public bool FillsRoom() => Node()["point"] is not null;

    /// <summary>A door's insertion point, in metres.</summary>
    public double[] Point() => [.. Node()["point"]!.AsArray().Select(v => v!.GetValue<double>())];

    /// <summary>The same object under another id, and for a door in another wall or a tag of another object.</summary>
    public ObjectRecord WithIds(Guid id, Guid? host)
    {
        JsonObject node = Node();
        node["id"] = id.ToString();
        if (host is { } element && Kind == ObjectKind.Tag)
        {
            node["element"] = element.ToString();
        }
        else if (host is { } wall && node["host"] is JsonObject old)
        {
            old["wall"] = wall.ToString();
        }
        else if (host is { } slab && node["slab"] is JsonObject lying)
        {
            lying["slab"] = slab.ToString();
        }
        else if (host is { } roof && node["roof"] is JsonObject inRoof)
        {
            inRoof["roof"] = roof.ToString();
        }
        return new ObjectRecord(Kind, id, node.ToJsonString());
    }

    /// <summary>
    /// The name of the user string. Openings and windows have one of their own, because older versions would read them as doors.
    /// </summary>
    private static string Key(ObjectKind kind) => $"CurvaLite{kind}";

    private JsonObject Node() => JsonNode.Parse(Text)!.AsObject();

    private static ObjectRecord? Read(ObjectAttributes attributes, ObjectKind kind)
    {
        if (attributes.GetUserString(Key(kind)) is not { Length: > 0 } text)
        {
            return null;
        }
        try
        {
            using JsonDocument json = JsonDocument.Parse(text);
            return new ObjectRecord(kind, json.RootElement.GetProperty("id").GetGuid(), text);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            // Damaged data: the block stays an ordinary block.
            return null;
        }
    }
}