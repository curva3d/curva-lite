using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>Where an attribute of a style or a part comes from.</summary>
/// <param name="From">A source as the core names it, such as <c>by_layer</c>, or <see cref="Own"/>.</param>
/// <param name="Value">The own value as JSON, or null.</param>
[JsonConverter(typeof(ChoiceConverter))]
internal sealed record Choice(string From, string? Value = null)
{
    public const string ByObject = "by_object", ByParent = "by_parent", ByLayer = "by_layer", ByObjectLayer = "by_object_layer",
        ByMaterial = "by_material", ByDisplay = "by_display", ByClippingPlane = "by_clipping_plane", Hidden = "hidden",
        Default = "default", Hairline = "hairline", NoPrint = "no_print", Own = "own";

    /// <summary>The own value as a name or a colour.</summary>
    [JsonIgnore]
    public string? Text => Value is null ? null : JsonSerializer.Deserialize<string>(Value);

    /// <summary>The own value as a number.</summary>
    [JsonIgnore]
    public double? Number => Value is null ? null : JsonSerializer.Deserialize<double>(Value);

    /// <summary>The own value as a section style.</summary>
    [JsonIgnore]
    public SectionLook? Section => Value is null ? null : JsonSerializer.Deserialize<SectionLook>(Value, CoreSession.Names);

    /// <summary>A value of its own.</summary>
    public static Choice Of<T>(T value) => new(Own, JsonSerializer.Serialize(value, CoreSession.Names));
}

/// <summary>The core writes a source as a word, and an own value as <c>{"own": value}</c>.</summary>
internal sealed class ChoiceConverter : JsonConverter<Choice>
{
    /// <inheritdoc/>
    public override Choice Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument all = JsonDocument.ParseValue(ref reader);
        return all.RootElement.ValueKind switch
        {
            JsonValueKind.String => new Choice(all.RootElement.GetString()!),
            JsonValueKind.Object when all.RootElement.TryGetProperty(Choice.Own, out JsonElement value) => new Choice(Choice.Own, value.GetRawText()),
            _ => throw new JsonException("This is no attribute."),
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Choice value, JsonSerializerOptions options)
    {
        if (value.Value is not { } own)
        {
            writer.WriteStringValue(value.From);
            return;
        }
        writer.WriteStartObject();
        writer.WritePropertyName(Choice.Own);
        writer.WriteRawValue(own);
        writer.WriteEndObject();
    }
}

/// <summary>The hatch and the outline of what is cut. A colour or a line type that is null is that of the object.</summary>
/// <param name="Pattern">The name of a hatch pattern, or empty for none.</param>
/// <param name="Rotation">How far the pattern is turned, in degrees.</param>
/// <param name="Background">The colour behind it, or null for no fill.</param>
/// <param name="OutlineWidth">How many times wider the outline is than the lines of the object.</param>
internal sealed record SectionLook(
    string Pattern, double Scale, double Rotation, string? Colour, string? Background, bool Outline, string? OutlineColour,
    string? OutlineLineType, double OutlineWidth);

/// <summary>The attributes of a style, and those of its parts by name. The layers of a wall or a slab have theirs themselves.</summary>
internal sealed record StyleAttributes
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Choice>? Own { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Dictionary<string, Choice>>? Parts { get; init; }

    /// <summary>The own fields of the style and its values, as the core has them: <c>defs</c> and <c>values</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public System.Text.Json.Nodes.JsonObject? Fields { get; init; }
}

/// <summary>The names that the core has for attributes.</summary>
internal static class LookName
{
    public const string Layer = "layer", Visible = "visible", Material = "material", Colour = "colour", LineType = "line_type",
        LineTypeScale = "line_type_scale", PrintColour = "print_colour", PrintWidth = "print_width", SectionStyle = "section_style", Isocurves = "isocurves";
}

/// <summary>A part of a style that has attributes of its own.</summary>
/// <param name="Name">The name of the part, as its solids have it. Empty is the whole object.</param>
/// <param name="Label">What the user sees.</param>
internal sealed record StylePart(string Name, string Label);

/// <summary>Reads and changes the attributes of any style.</summary>
internal static class StyleLooks
{
    private static readonly StylePart[] Window = Same("Frame", "Sash", "Glazing", "Glazing bars", "Sill", "Hardware"),
        Door = Same("Frame", "Stop", "Leaf", "Hardware"), Railing = Same("Posts", "Top rail", "Infill"), CurtainWall = Same("Frame members", "Panels");

    private static readonly StylePart[] Coating = Same("Coating");

    /// <summary>The name of a layer of a wall or a slab as a part.</summary>
    public static string LayerPart(int index) => $"Layer {index + 1}";

    /// <summary>Whether a part has such a name. The first layer can be missing, when it is hidden.</summary>
    public static bool IsLayerPart(string? name) => name?.StartsWith("Layer ", StringComparison.Ordinal) == true;

    /// <summary>The parts of a style, without the whole.</summary>
    public static StylePart[] Parts(this IStyle style) => style switch
    {
        LayerStyle layers => [.. layers.Layers.Select((l, i) => new StylePart(LayerPart(i), $"{LayerPart(i)}: {l.Name}"))],
        WindowStyle => Window,
        ProfileStyle { Coating: not null } => Coating,
        DoorStyle => Door,
        RailingStyle => Railing,
        CurtainWallStyle => CurtainWall,
        _ => [],
    };

    /// <summary>The attributes that a style or a part gives another source than it starts with.</summary>
    public static Dictionary<string, Choice> Looks(this IStyle style, string part) =>
        (part.Length == 0 ? style.Attributes?.Own
            : style is LayerStyle layers ? layers.Layers.Where((_, i) => LayerPart(i) == part).FirstOrDefault()?.Attributes
            : style.Attributes?.Parts?.GetValueOrDefault(part)) ?? [];

    /// <summary>The same style with other attributes of a part or of the whole.</summary>
    public static IStyle With(this IStyle style, string part, Dictionary<string, Choice> looks)
    {
        StyleAttributes all = style.Attributes ?? new StyleAttributes();
        if (part.Length == 0)
        {
            return style.Looking(all with { Own = looks });
        }
        return style is LayerStyle layers
            ? layers with { Layers = [.. layers.Layers.Select((l, i) => LayerPart(i) == part ? l with { Attributes = looks } : l)] }
            : style.Looking(all with { Parts = new Dictionary<string, Dictionary<string, Choice>>(all.Parts ?? []) { [part] = looks } });
    }

    private static StylePart[] Same(params string[] names) => [.. names.Select(n => new StylePart(n, n))];
}
