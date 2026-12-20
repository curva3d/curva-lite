using System.Drawing;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;

namespace CurvaLite.Drawings;

/// <summary>
/// What the style of a drawing changes about its parts: the looks of what is seen beyond the cut and of the outline of what is
/// cut, and the attributes of the title and the boundary. What a style does not say stays as the drawing makes it.
/// </summary>
internal sealed class DrawingLook
{
    private readonly JsonElement style;

    private DrawingLook(JsonElement style) => this.style = style;

    /// <summary>The look that the record of a drawing asks for, or null when it has no style.</summary>
    public static DrawingLook? Of(JsonElement record) =>
        record.TryGetProperty("settings", out JsonElement settings) && settings.TryGetProperty("drawing_style", out JsonElement style)
        && style.ValueKind == JsonValueKind.Object ? new DrawingLook(style) : null;

    /// <summary>Whether the parts of this kind are shown at all.</summary>
    public bool Shows(PartKind kind) => kind switch
    {
        PartKind.Title or PartKind.Boundary => Flag(style, "visible") ?? true,
        PartKind.Cut => !(Group("cut") is { } cut && Flag(cut, "outline_visible") == false),
        _ => true,
    };

    /// <summary>The height of the letters of the title, in metres, or null for the usual one.</summary>
    public double? TextHeight => Number(style, "text_height");

    /// <summary>How the title stands under the drawing: 0 at its left, 0.5 in the middle, 1 at its right.</summary>
    public double Alignment => Text(style, "alignment") switch { "left" => 0, "right" => 1, _ => 0.5 };

    /// <summary>Give a part the looks that the style says.</summary>
    public void Apply(RhinoDoc doc, ObjectAttributes made, PartKind kind)
    {
        switch (kind)
        {
            case PartKind.Beyond:
                Set(doc, made, Group("seen"), false);
                break;
            case PartKind.Cut:
                Set(doc, made, Group("cut"), true);
                break;
            case PartKind.Title or PartKind.Boundary:
                Set(doc, made, style, true);
                if (Text(style, "layer") is { Length: > 0 } path)
                {
                    int layer = doc.Layers.FindByFullPath(path, -1) is >= 0 and int found ? found : doc.Layers.AddPath(path);
                    if (layer >= 0)
                    {
                        made.LayerIndex = layer;
                    }
                }
                break;
        }
    }

    private void Set(RhinoDoc doc, ObjectAttributes made, JsonElement? group, bool hasPrintColour)
    {
        if (group is not { } look)
        {
            return;
        }
        if (Text(look, "colour") is { Length: > 0 } colour)
        {
            (made.ColorSource, made.ObjectColor) = (ObjectColorSource.ColorFromObject, ColorTranslator.FromHtml(colour));
        }
        if (Text(look, "line_type") is { Length: > 0 } name && doc.Linetypes.FindName(name) is { IsDeleted: false } found)
        {
            (made.LinetypeSource, made.LinetypeIndex) = (ObjectLinetypeSource.LinetypeFromObject, found.Index);
        }
        if (Number(look, "print_width") is { } width)
        {
            (made.PlotWeightSource, made.PlotWeight) = (ObjectPlotWeightSource.PlotWeightFromObject, width);
        }
        if (hasPrintColour && Text(look, "print_colour") is { Length: > 0 } print)
        {
            (made.PlotColorSource, made.PlotColor) = (ObjectPlotColorSource.PlotColorFromObject, ColorTranslator.FromHtml(print));
        }
    }

    private JsonElement? Group(string name) => style.TryGetProperty(name, out JsonElement group) && group.ValueKind == JsonValueKind.Object ? group : null;

    private static string Text(JsonElement of, string name) => of.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    private static double? Number(JsonElement of, string name) => of.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static bool? Flag(JsonElement of, string name) =>
        of.TryGetProperty(name, out JsonElement v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
}
