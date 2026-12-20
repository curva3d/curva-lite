using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The edits of own fields. Typed values are in the units of the file; the core converts them.</summary>
internal static class FieldEdits
{
    /// <summary>Add a field to the file.</summary>
    public static JsonObject AddDocumentField(FieldDefinition field) => new()
    {
        ["do"] = "add_document_field",
        ["field"] = Definition(field),
    };

    /// <summary>Change a field of the file, by the name it has.</summary>
    public static JsonObject EditDocumentField(string name, FieldDefinition field) => new()
    {
        ["do"] = "edit_document_field",
        ["name"] = name,
        ["field"] = Definition(field),
    };

    /// <summary>Remove a field of the file and its values on every object.</summary>
    public static JsonObject RemoveDocumentField(string name) => new() { ["do"] = "remove_document_field", ["name"] = name };

    /// <summary>Type the starting value of a field of the file. Empty text takes it away.</summary>
    public static JsonObject TypeDocumentValue(string name, string text, double unit) => new()
    {
        ["do"] = "type_document_value",
        ["name"] = name,
        ["text"] = text,
        ["unit"] = unit,
    };

    /// <summary>Type the value of a field on one object. Empty text takes it away.</summary>
    public static JsonObject TypeValue(Guid id, string name, string text, double unit) => new()
    {
        ["do"] = "type_value",
        ["id"] = id.ToString(),
        ["name"] = name,
        ["text"] = text,
        ["unit"] = unit,
    };

    /// <summary>The name of the field that a table column or a text names as <c>parameters["Name"]</c>, or null.</summary>
    public static string? NameOf(string key) =>
        key.StartsWith("parameters[\"", StringComparison.Ordinal) && key.EndsWith("\"]", StringComparison.Ordinal) ? key[12..^2] : null;

    private static JsonObject Definition(FieldDefinition field) => new()
    {
        ["name"] = field.Name,
        ["category"] = field.Category,
        ["kind"] = field.Kind,
        ["description"] = field.Description,
        ["objects"] = new JsonArray(field.Objects.Select(o => (JsonNode)JsonValue.Create(o)!).ToArray()),
        ["layers"] = new JsonArray(field.Layers.Select(l => (JsonNode)JsonValue.Create(l)!).ToArray()),
    };
}
