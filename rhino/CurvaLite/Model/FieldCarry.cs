using System.Text.Json.Nodes;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>
/// What an object takes along about its own fields when it is copied to another file: the definitions of the fields of the
/// file that it has values of. It is a user string next to the record, so Rhino keeps it through copy and paste. The file the
/// object comes into makes the fields it lacks.
/// </summary>
internal static class FieldCarry
{
    private const string Key = "CurvaLiteFields";

    /// <summary>The text to keep with a record: the definitions of its fields, or null when it has no values.</summary>
    public static string? TextFor(ObjectRecord record, FieldStore store)
    {
        if (JsonNode.Parse(record.Text)?["fields"] is not JsonObject values || values.Count == 0)
        {
            return null;
        }
        string[] names = [.. values.Select(v => v.Key)];
        JsonArray defs = [.. (store.Peek()["defs"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(d => names.Contains(d["name"]?.GetValue<string>() ?? "", StringComparer.OrdinalIgnoreCase))
            .Select(d => d.DeepClone())];
        return defs.Count == 0 ? null : new JsonObject { ["defs"] = defs }.ToJsonString();
    }

    /// <summary>Keep the definitions with the record that is written.</summary>
    public static void Write(ObjectAttributes attributes, ObjectRecord record, FieldStore store)
    {
        if (TextFor(record, store) is { } text)
        {
            attributes.SetUserString(Key, text);
        }
        else if (attributes.GetUserString(Key) is not null)
        {
            attributes.DeleteUserString(Key);
        }
    }

    /// <summary>Whether the definitions kept with a block are not those that its record needs now.</summary>
    public static bool IsStale(RhinoObject block, ObjectRecord record, FieldStore store) =>
        block.Attributes.GetUserString(Key) != TextFor(record, store);

    /// <summary>The fields of the file the blocks come from, as far as they have values of them.</summary>
    public static JsonObject Source(IEnumerable<RhinoObject> blocks)
    {
        JsonArray all = [];
        foreach (RhinoObject block in blocks)
        {
            if (block.Attributes.GetUserString(Key) is not { Length: > 0 } text)
            {
                continue;
            }
            try
            {
                foreach (JsonObject def in (JsonNode.Parse(text)?["defs"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (!all.OfType<JsonObject>().Any(d => string.Equals(d["name"]?.GetValue<string>(), def["name"]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase)))
                    {
                        all.Add(def.DeepClone());
                    }
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Damaged text: the values come without their fields.
            }
        }
        return new JsonObject { ["defs"] = all };
    }
}
