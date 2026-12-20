using System.Text.Json;
using CurvaLite.Core;

namespace CurvaLite;

/// <summary>The looks of a section line that its style gives: colour, line type, print colour and width, layer, and whether it shows.</summary>
internal static class SectionLooks
{
    /// <summary>The looks of the whole line, or null when the style leaves all to the layer.</summary>
    public static Dictionary<string, Dictionary<string, Choice>>? Of(JsonElement style)
    {
        if (style.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        Dictionary<string, Choice> look = [];
        string Text(string name) => style.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        void Own(string attribute, string name)
        {
            if (Text(name) is { Length: > 0 } text)
            {
                look[attribute] = Choice.Of(text);
            }
        }
        Own(LookName.Layer, "layer");
        Own(LookName.Colour, "colour");
        Own(LookName.LineType, "line_type");
        Own(LookName.PrintColour, "print_colour");
        if (style.TryGetProperty("line_type_scale", out JsonElement scale) && scale.ValueKind == JsonValueKind.Number && scale.GetDouble() != 1)
        {
            look[LookName.LineTypeScale] = Choice.Of(scale.GetDouble());
        }
        if (style.TryGetProperty("print_width", out JsonElement width) && width.ValueKind == JsonValueKind.Number)
        {
            look[LookName.PrintWidth] = Choice.Of(width.GetDouble());
        }
        if (style.TryGetProperty("visible", out JsonElement visible) && visible.ValueKind == JsonValueKind.False)
        {
            look[LookName.Visible] = new Choice(Choice.Hidden);
        }
        return look.Count == 0 ? null : new Dictionary<string, Dictionary<string, Choice>> { [""] = look };
    }
}
