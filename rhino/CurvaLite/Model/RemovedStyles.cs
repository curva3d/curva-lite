using System.Text.Json.Nodes;
using Rhino;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>
/// Styles made with Grasshopper, which 0.1.5 had and later versions have not. A file with one is left alone; see
/// <see cref="Models.Read"/>. This is for the objects with one that come into another file with an import or a paste.
/// </summary>
internal static class RemovedStyles
{
    /// <summary>The name of what 0.1.5 saved in such a style.</summary>
    public const string Key = "grasshopper";

    public static bool IsStyle(JsonNode? style) => (style as JsonObject)?[Key] is not null;

    public static bool IsIn(ObjectRecord record) =>
        record.Text.Contains(Key, StringComparison.Ordinal) && IsStyle(JsonNode.Parse(record.Text)?["style"]);

    /// <summary>
    /// Turn the new objects with such a style into ordinary blocks, which look the same. With their record, the file could
    /// not be read the next time.
    /// </summary>
    /// <returns>Those objects.</returns>
    public static Guid[] MakePlain(DocumentModel model, IEnumerable<Guid> ids)
    {
        InstanceObject[] found = [.. ids.Where(id => model.Get(id) is null).Select(model.Block).OfType<InstanceObject>()
            .Where(b => ObjectRecord.Read(b) is { } record && IsIn(record))];
        foreach (InstanceObject block in found)
        {
            using ObjectAttributes attributes = block.Attributes.Duplicate();
            ObjectRecord.Remove(attributes);
            model.Doc.Objects.ModifyAttributes(block, attributes, true);
            // Blocks with a name that Curva Lite gives are for its own objects only.
            if (block.InstanceDefinition is { } definition && Definitions.IsOurs(definition) && model.Objects.Values.All(o => o.Definition != definition.Id))
            {
                string name = $"Made with Grasshopper {definition.Id.ToString("N")[..16].ToUpperInvariant()}";
                model.Doc.InstanceDefinitions.Modify(definition.Index, name, definition.Description, true);
            }
        }
        if (found.Length > 0)
        {
            RhinoApp.WriteLine($"Objects with a style made with Grasshopper: {found.Length}. This version of Curva Lite has no such styles, so here they are ordinary blocks.");
        }
        return [.. found.Select(b => b.Id)];
    }
}
