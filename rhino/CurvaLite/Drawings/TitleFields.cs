using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CurvaLite.UI;
using Rhino;

namespace CurvaLite.Drawings;

/// <summary>
/// The own fields of a drawing in its title: <c>%&lt;parameters["Sheet"]&gt;%</c> shows the value that the drawing has, or else the
/// value that the style of the drawing has, or else the
/// starting value that the file has, unless the field is limited to other kinds. A field that nothing has shows as nothing.
/// </summary>
internal static partial class TitleFields
{
    [GeneratedRegex("""%<\s*parameters\["([^"]*)"\]\s*>%""", RegexOptions.IgnoreCase)]
    private static partial Regex Parameter();

    /// <summary>The title with the values put in.</summary>
    public static string Fill(RhinoDoc doc, string title, JsonElement settings, string kind)
    {
        if (!title.Contains('%', StringComparison.Ordinal))
        {
            return title;
        }
        JsonObject? own = settings.TryGetProperty("fields", out JsonElement fields) ? JsonNode.Parse(fields.GetRawText()) as JsonObject : null;
        JsonObject? ofStyle = settings.TryGetProperty("drawing_style", out JsonElement style) && style.ValueKind == JsonValueKind.Object
            && style.TryGetProperty("fields", out JsonElement styleFields) && JsonNode.Parse(styleFields.GetRawText()) is JsonObject list
            ? list["values"] as JsonObject : null;
        JsonObject file = Models.Find(doc)?.Fields.Peek() as JsonObject ?? [];
        JsonObject? starting = file["values"] as JsonObject;
        // A field of the file that is limited to walls, say, or to the other kind of drawing, has no value here.
        string[] elsewhere = [.. FieldText.Definitions(file).Where(d => d.Objects.Length > 0 && !d.Objects.Contains(kind)).Select(d => d.Name)];
        return Parameter().Replace(title, match => Show(Find(own, match.Groups[1].Value) ?? Find(ofStyle, match.Groups[1].Value) ?? (elsewhere.Contains(match.Groups[1].Value, StringComparer.OrdinalIgnoreCase) ? null : Find(starting, match.Groups[1].Value))));
    }

    private static JsonNode? Find(JsonObject? values, string name) =>
        values?.FirstOrDefault(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static string Show(JsonNode? value) => value is JsonValue json
        ? json.GetValueKind() switch
        {
            JsonValueKind.String => json.GetValue<string>(),
            JsonValueKind.True => "Yes",
            JsonValueKind.False => "No",
            JsonValueKind.Number => json.GetValue<double>().ToString("0.########", CultureInfo.InvariantCulture),
            _ => "",
        }
        : "";
}
