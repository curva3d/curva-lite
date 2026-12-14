using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Input;

namespace CurvaLite.UI;

/// <summary>How a setting is shown and typed.</summary>
internal enum FieldKind
{
    Text,
    Toggle,
    Length,

    /// <summary>A length that can be left to Curva Lite.</summary>
    AutomaticLength,
    Percent,
    Choice,

    /// <summary>A choice from the wall styles of the document.</summary>
    WallStyle,
}

/// <summary>One setting of the core, for the panels and the command line.</summary>
/// <param name="Key">Its name in the core.</param>
/// <param name="Label">Its name for the user.</param>
/// <param name="Kind">How it is shown.</param>
/// <param name="Choices">The core's values and their names, for a choice that is the same in every document.</param>
internal sealed record SettingField(string Key, string Label, FieldKind Kind, params (string Value, string Label)[] Choices)
{
    private static readonly (string, string)[] Sides = [("left", "Left"), ("centre", "Centre"), ("right", "Right")];

    private static readonly SettingField LinkToLevel = new("link_to_level", "Link to level", FieldKind.Toggle);

    private static readonly SettingField[] WallFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.WallStyle),
        new("load_bearing", "Load bearing", FieldKind.Toggle),
        new("height", "Height", FieldKind.AutomaticLength),
        new("elevation", "Elevation", FieldKind.Length),
        new("alignment", "Alignment", FieldKind.Choice, Sides),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("cleanup_radius", "Cleanup radius", FieldKind.AutomaticLength),
        new("maximum_extension", "Maximum extension", FieldKind.Length),
        LinkToLevel,
    ];

    private static readonly SettingField[] DoorFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.Choice, ("Hinged", "Hinged")),
        new("width", "Width", FieldKind.Length),
        new("height", "Height", FieldKind.Length),
        new("cut_depth", "Cut depth", FieldKind.AutomaticLength),
        new("alignment", "Alignment", FieldKind.Choice, ("exterior", "Exterior"), ("centre", "Centre"), ("interior", "Interior")),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("horizontal_alignment", "Horizontal alignment", FieldKind.Choice, Sides),
        new("vertical_alignment", "Vertical alignment", FieldKind.Choice, ("bottom", "Bottom"), ("top", "Top")),
        new("elevation", "Elevation", FieldKind.Length),
        new("opens_to", "Opening side", FieldKind.Choice, ("left", "Left"), ("right", "Right")),
        new("maximum_aperture", "Maximum aperture", FieldKind.Percent),
        new("aperture", "Aperture", FieldKind.Percent),
        LinkToLevel,
    ];

    private static readonly SettingField[] SectionFields =
    [
        new("reference", "Reference", FieldKind.Text),
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("elevation", "Elevation", FieldKind.Length),
        new("depth", "Depth", FieldKind.Length),
    ];

    private static readonly SettingField[] OpeningFields = [.. DoorFields.Where(f => Starting(ObjectKind.Opening).ContainsKey(f.Key))];

    /// <summary>The name on the command line, which has no spaces.</summary>
    public string Option => string.Concat(Label.Split(' ').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    public static IReadOnlyList<SettingField> Of(ObjectKind kind) => kind switch
    {
        ObjectKind.Wall => WallFields,
        ObjectKind.Door => DoorFields,
        ObjectKind.Section => SectionFields,
        _ => OpeningFields,
    };

    /// <summary>The settings an object starts with.</summary>
    public static JsonObject Starting(ObjectKind kind) =>
        JsonObject.Create(CoreSession.Defaults.GetProperty(kind.ToString().ToLowerInvariant()).Clone())!;

    /// <summary>The core's values and their names, for a choice in this document.</summary>
    public (string Value, string Label)[] ChoicesIn(RhinoDoc doc) =>
        Kind == FieldKind.WallStyle ? [.. StyleStore.Of(doc).Select(s => (s.Name, s.Name))] : Choices;

    /// <summary>A text as a name on the command line, where a space ends what is typed.</summary>
    public static string AsOption(string text) => string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

    /// <summary>A value as the user sees it. Empty for an automatic one.</summary>
    public string Show(JsonNode? value, RhinoDoc doc) => Kind switch
    {
        _ when value is null => "",
        FieldKind.Length or FieldKind.AutomaticLength => ShowLength(value.GetValue<double>(), doc),
        FieldKind.Percent => value.GetValue<double>().ToString("0.###", CultureInfo.CurrentCulture) + "%",
        FieldKind.Choice => Choices.FirstOrDefault(c => c.Value == value.GetValue<string>()).Label ?? value.GetValue<string>(),
        FieldKind.Toggle => value.GetValue<bool>() ? "Yes" : "No",
        _ => value.GetValue<string>(),
    };

    /// <summary>What an automatic value is now, where that does not depend on the object.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="style">The name of the wall style, or null when that differs and for a door.</param>
    /// <param name="scale">How many times larger the object is than its style, or null when that differs.</param>
    public string Automatic(RhinoDoc doc, string? style, double? scale)
    {
        WallStyle? known = StyleStore.Of(doc).FirstOrDefault(s => s.Name == style);
        double? value = Key switch
        {
            "height" => known?.Height * scale,
            "cleanup_radius" => known?.Thickness / 2 * scale,
            _ => null,
        };
        return value is { } length ? $"Automatic ({ShowLength(length, doc)})" : "Automatic";
    }

    /// <summary>What the user typed as a value for the core.</summary>
    /// <returns>False when it cannot be read.</returns>
    public bool Read(string typed, RhinoDoc doc, out JsonNode? value)
    {
        typed = typed.Trim();
        value = null;
        switch (Kind)
        {
            case FieldKind.AutomaticLength when typed.Length == 0 || typed.StartsWith("Auto", StringComparison.OrdinalIgnoreCase):
                return true;
            case FieldKind.Length or FieldKind.AutomaticLength:
                bool isLength = ReadLength(typed, doc, out double length);
                value = length;
                return isLength;
            case FieldKind.Percent:
                bool isNumber = double.TryParse(typed.TrimEnd('%', ' '), NumberStyles.Float, CultureInfo.CurrentCulture, out double number);
                value = number;
                return isNumber;
            case FieldKind.Toggle:
                value = typed.StartsWith('Y') || typed.StartsWith('y');
                return true;
            case FieldKind.Choice:
                value = Choices.FirstOrDefault(c => c.Label == typed || c.Value == typed).Value;
                return value is not null;
            case FieldKind.WallStyle:
                string[] names = [.. StyleStore.Of(doc).Select(s => s.Name)];
                value = names.FirstOrDefault(n => n == typed)
                    ?? names.FirstOrDefault(n => AsOption(n).Equals(AsOption(typed), StringComparison.OrdinalIgnoreCase));
                return value is not null;
            default:
                value = typed;
                return true;
        }
    }

    /// <summary>The length that the user typed, in metres.</summary>
    /// <returns>False when it cannot be read.</returns>
    public static bool ReadLength(string typed, RhinoDoc doc, out double metres)
    {
        typed = typed.Trim();
        metres = 0;
        if (typed.Length == 0
            || StringParser.ParseLengthExpession(typed, StringParserSettings.DefaultParseSettings, doc.ModelUnitSystem, out double length) != typed.Length)
        {
            return false;
        }
        metres = length / Units.Of(doc).Scale;
        return true;
    }

    /// <summary>A length in the document's unit, written as Rhino writes lengths.</summary>
    public static string ShowLength(double metres, RhinoDoc doc) =>
        doc.FormatNumber(metres * Units.Of(doc).Scale, true, true);

    /// <summary>
    /// A length with all its digits, for a list where it is typed. Rhino shows fewer elsewhere, and a board of 12.5 mm
    /// is 0.0125 m.
    /// </summary>
    public static string ShowExactly(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.CurrentCulture)
        + " " + doc.GetUnitSystemName(true, false, true, true);
}
