using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// The blocks that styles name, which a file of styles carries along, as docs/behaviour/41-small-commands.md section 9 says. Each
/// block is written as a small Rhino file inside the text of the styles, under <c>"blocks"</c>: <c>{"name": ..., "data": base64}</c>.
/// A block that the document has already is left as it is, as for layers and materials.
/// </summary>
internal static class StyleBlocks
{
    private const string Key = "blocks", Own = "Curva Lite ";

    /// <summary>The names of the blocks that the chosen styles of a text name. Blocks that Curva Lite made for its own objects are not among them.</summary>
    /// <param name="text">The text of a file of styles.</param>
    /// <param name="only">Which styles, as the core takes it, or null for all.</param>
    public static string[] Named(string text, JsonObject? only)
    {
        if (JsonNode.Parse(text)?["kinds"] is not JsonObject kinds)
        {
            return [];
        }
        SortedSet<string> names = [];
        foreach ((string kind, JsonNode? list) in kinds)
        {
            if (Wanted(only, kind) is { } wanted)
            {
                Walk(list, wanted.Length == 0 ? null : wanted, names);
            }
        }
        names.RemoveWhere(n => n.StartsWith(Own, StringComparison.Ordinal));
        return [.. names];
    }

    /// <summary>The styles to take of a kind: none for a kind that is not wanted, an empty list for all of them.</summary>
    private static string[]? Wanted(JsonObject? only, string kind)
    {
        JsonObject? styles = only?["styles"] as JsonObject;
        JsonArray? kinds = only?["kinds"] as JsonArray;
        if (styles?[kind] is JsonArray these)
        {
            return [.. these.Select(n => n?.GetValue<string>() ?? "")];
        }
        bool all = (kinds is null || kinds.Count == 0) && (styles is null || styles.Count == 0);
        return all || kinds?.Any(k => k?.GetValue<string>() == kind) == true ? [] : null;
    }

    private static void Walk(JsonNode? node, string[]? styles, SortedSet<string> names)
    {
        switch (node)
        {
            case JsonObject item:
                if (item["name"] is JsonValue name && name.TryGetValue(out string? styleName)
                    && item[Key] is JsonObject blocks && (styles is null || styles.Contains(styleName)))
                {
                    foreach (string way in new[] { "model", "plan" })
                    {
                        if (blocks[way] is JsonValue block && block.TryGetValue(out string? wanted) && wanted.Length > 0)
                        {
                            names.Add(wanted);
                        }
                    }
                }
                foreach (KeyValuePair<string, JsonNode?> child in item)
                {
                    Walk(child.Value, styles, names);
                }
                break;
            case JsonArray all:
                foreach (JsonNode? child in all)
                {
                    Walk(child, styles, names);
                }
                break;
        }
    }

    /// <summary>The text with the blocks of a document that its styles name. Without any, the text stays as it is.</summary>
    public static string Add(string text, RhinoDoc doc)
    {
        JsonArray packed = [];
        foreach (string name in Named(text, null))
        {
            if (doc.InstanceDefinitions.Find(name) is { IsDeleted: false } definition)
            {
                packed.Add(Pack(name, definition.GetObjects().Select(o => (o.Geometry, o.Attributes)), doc.ModelUnitSystem));
            }
        }
        return With(text, packed);
    }

    /// <summary>The text with the blocks of a Rhino file that its styles name.</summary>
    public static string Add(string text, File3dm file)
    {
        JsonArray packed = [];
        foreach (string name in Named(text, null))
        {
            if (file.AllInstanceDefinitions.FindName(name) is { } definition)
            {
                Guid[] ids = definition.GetObjectIds();
                packed.Add(Pack(name, file.Objects.Where(o => ids.Contains(o.Id)).Select(o => (o.Geometry, o.Attributes)), file.Settings.ModelUnitSystem));
            }
        }
        return With(text, packed);
    }

    private static string With(string text, JsonArray packed)
    {
        if (packed.Count == 0 || JsonNode.Parse(text) is not JsonObject root)
        {
            return text;
        }
        root[Key] = packed;
        return root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonObject Pack(string name, IEnumerable<(GeometryBase Geometry, ObjectAttributes Attributes)> parts, UnitSystem units)
    {
        using File3dm file = new();
        file.Settings.ModelUnitSystem = units;
        foreach ((GeometryBase geometry, ObjectAttributes attributes) in parts)
        {
            ObjectAttributes own = attributes.Duplicate();
            own.ObjectId = Guid.Empty;
            own.LayerIndex = 0;
            file.Objects.Add(geometry.Duplicate(), own);
        }
        return new JsonObject { ["name"] = name, ["data"] = Convert.ToBase64String(file.ToByteArray()) };
    }

    /// <summary>Make the blocks of a text that the chosen styles name and the document does not have. They are part of the undo step that is open.</summary>
    /// <returns>How many blocks were made.</returns>
    public static int Ensure(RhinoDoc doc, string text, JsonObject? only)
    {
        if (JsonNode.Parse(text)?[Key] is not JsonArray packed)
        {
            return 0;
        }
        string[] wanted = Named(text, only);
        int made = 0;
        foreach (JsonNode? item in packed)
        {
            if (item?["name"]?.GetValue<string>() is not { } name || !wanted.Contains(name) || doc.InstanceDefinitions.Find(name) is { IsDeleted: false }
                || item["data"]?.GetValue<string>() is not { } data)
            {
                continue;
            }
            using File3dm? file = File3dm.FromByteArray(Convert.FromBase64String(data));
            if (file is null)
            {
                continue;
            }
            double scale = RhinoMath.UnitScale(file.Settings.ModelUnitSystem, doc.ModelUnitSystem);
            List<GeometryBase> geometry = [];
            List<ObjectAttributes> attributes = [];
            foreach (File3dmObject part in file.Objects)
            {
                GeometryBase copy = part.Geometry.Duplicate();
                copy.Transform(Transform.Scale(Point3d.Origin, scale));
                geometry.Add(copy);
                ObjectAttributes own = part.Attributes.Duplicate();
                own.LayerIndex = doc.Layers.CurrentLayerIndex;
                own.ObjectId = Guid.Empty;
                attributes.Add(own);
            }
            if (geometry.Count > 0 && doc.InstanceDefinitions.Add(name, "", Point3d.Origin, geometry, attributes) >= 0)
            {
                made++;
            }
        }
        return made;
    }
}
