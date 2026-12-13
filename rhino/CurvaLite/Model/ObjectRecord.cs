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
}

/// <summary>
/// The core's record of an object, as it is saved on its block. It is a user string, so Rhino keeps it
/// through save, copy, paste and undo, also when Curva Lite is not installed.
/// </summary>
internal sealed record ObjectRecord(ObjectKind Kind, Guid Id, string Text)
{
    private const string WallKey = "CurvaLiteWall";
    private const string DoorKey = "CurvaLiteDoor";
    private const string UnitKey = "CurvaLiteUnit";

    public static ObjectRecord From(ObjectKind kind, JsonElement record) =>
        new(kind, record.GetProperty("id").GetGuid(), record.GetRawText());

    /// <summary>The record on a block in the model, or null when it is not a wall or door.</summary>
    public static ObjectRecord? Read(RhinoObject? item)
    {
        if (item is not InstanceObject || item.IsReference || item.Attributes.IsInstanceDefinitionObject)
        {
            return null;
        }
        return Read(item.Attributes, ObjectKind.Wall, WallKey) ?? Read(item.Attributes, ObjectKind.Door, DoorKey);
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
        attributes.SetUserString(Kind == ObjectKind.Wall ? WallKey : DoorKey, Text);
        attributes.SetUserString(UnitKey, units.Scale.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>How many times larger it is than its shape.</summary>
    public double Scale() => Node()["scale"]?.GetValue<double>() ?? 1;

    /// <summary>The settings, to change or show.</summary>
    public JsonObject Settings() => Node()["settings"]?.AsObject().DeepClone().AsObject() ?? [];

    /// <summary>The wall a door is in.</summary>
    public Guid? Host() => Node()["host"]?["wall"]?.GetValue<string>() is { } id ? Guid.Parse(id) : null;

    /// <summary>A door's insertion point, in metres.</summary>
    public double[] Point() => [.. Node()["point"]!.AsArray().Select(v => v!.GetValue<double>())];

    /// <summary>The same object under another id, and for a door in another wall.</summary>
    public ObjectRecord WithIds(Guid id, Guid? host)
    {
        JsonObject node = Node();
        node["id"] = id.ToString();
        if (host is { } wall && node["host"] is JsonObject old)
        {
            old["wall"] = wall.ToString();
        }
        return new ObjectRecord(Kind, id, node.ToJsonString());
    }

    private JsonObject Node() => JsonNode.Parse(Text)!.AsObject();

    private static ObjectRecord? Read(ObjectAttributes attributes, ObjectKind kind, string key)
    {
        if (attributes.GetUserString(key) is not { Length: > 0 } text)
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