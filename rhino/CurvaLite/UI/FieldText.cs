using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite.UI;

/// <summary>How the values of own fields are written for the user and read back.</summary>
internal static class FieldText
{
    /// <summary>A value as the user reads and types it. Numbers are in the units of the file already.</summary>
    public static string Show(JsonNode? value)
    {
        if (value is not JsonValue json)
        {
            return "";
        }
        return json.GetValueKind() switch
        {
            JsonValueKind.String => json.GetValue<string>(),
            JsonValueKind.True => "Yes",
            JsonValueKind.False => "No",
            JsonValueKind.Number => json.GetValue<double>().ToString("0.########", CultureInfo.InvariantCulture),
            _ => "",
        };
    }

    /// <summary>A value that the core keeps in metres, square metres and so on, as the units of the file write it.</summary>
    public static JsonNode? InFileUnits(JsonNode? value, string kind, double unit)
    {
        double factor = Factor(kind, unit);
        return value is JsonValue json && json.GetValueKind() == JsonValueKind.Number && factor != 1
            ? JsonValue.Create(json.GetValue<double>() * factor)
            : value?.DeepClone();
    }

    private static double Factor(string kind, double unit) => kind switch
    {
        "length" => unit,
        "area" => unit * unit,
        "volume" => unit * unit * unit,
        _ => 1,
    };

    /// <summary>The fields of a style as the core has them, always with both lists.</summary>
    public static JsonObject FieldsOf(IStyle style) => (JsonObject?)style.Attributes?.Fields?.DeepClone() ?? [];

    /// <summary>The definitions in a list of fields.</summary>
    public static FieldDefinition[] Definitions(JsonObject fields) =>
        fields["defs"]?.Deserialize<FieldDefinition[]>(CoreSession.Names) ?? [];

    /// <summary>The same style with other fields. A style without fields and values has none.</summary>
    public static IStyle With(IStyle style, JsonObject fields)
    {
        bool isEmpty = (fields["defs"] as JsonArray)?.Count is null or 0 && (fields["values"] as JsonObject)?.Count is null or 0;
        StyleAttributes all = style.Attributes ?? new StyleAttributes();
        return style.Looking(all with { Fields = isEmpty ? null : fields });
    }
}
