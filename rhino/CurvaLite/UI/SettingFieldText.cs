using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Input;

namespace CurvaLite.UI;

// How a setting is shown to the user, and read from what the user types.
internal sealed partial record SettingField
{
    /// <summary>The levels of a document by name. With several buildings, the name of the building comes first.</summary>
    public static (string Value, string Label)[] Levels(RhinoDoc doc)
    {
        Building[] buildings = LevelStore.Find(doc)?.List.Buildings ?? [];
        return Distinct(buildings.SelectMany(b => b.Levels.Select(l =>
            (l.Id.ToString(), buildings.Length > 1 ? $"{b.Name}, {l.Name}" : l.Name))));
    }

    private static (string Value, string Label)[] Sections(DocumentModel model) => Distinct(model.Core.Sections().Order.Select(id =>
        (id.ToString(), model.Get(id)?.Record.Settings()["reference"]?.GetValue<string>().Trim() is { Length: > 0 } name ? name : "Section")));

    /// <summary>Number the names that come more than once, so that each can be chosen.</summary>
    private static (string Value, string Label)[] Distinct(IEnumerable<(string Value, string Label)> all)
    {
        Dictionary<string, int> seen = [];
        return [.. all.Select(c =>
        {
            int times = seen[c.Label] = seen.GetValueOrDefault(c.Label) + 1;
            return (c.Value, times == 1 ? c.Label : $"{c.Label} ({times})");
        })];
    }

    /// <summary>A text as a name on the command line, where a space ends what is typed.</summary>
    public static string AsOption(string text) => string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

    /// <summary>
    /// Whether a typed text means a name. On the command line a space is an underscore, and an underscore in front says
    /// that a word is English.
    /// </summary>
    public static bool Means(string typed, string name) =>
        AsOption(typed).TrimStart('_').Equals(AsOption(name).TrimStart('_'), StringComparison.OrdinalIgnoreCase);

    /// <summary>A value as the user sees it. Empty for an automatic one.</summary>
    public string Show(JsonNode? value, RhinoDoc doc) => Kind switch
    {
        _ when value is null => Kind == FieldKind.Profile ? MemberSizes.Other : "",
        // A depth of nothing: no hole in the wall.
        _ when Key == "cut_depth" && value.GetValue<double>() == 0 => "None",
        FieldKind.Length or FieldKind.AutomaticLength or FieldKind.ShownLength => ShowLength(value.GetValue<double>(), doc),
        FieldKind.AutomaticCount => value.ToJsonString(),
        FieldKind.Whole => value.GetValue<int>().ToString(CultureInfo.CurrentCulture),
        FieldKind.Position => string.Join(", ", value.AsArray().Select(v => ShowCoordinate(v!.GetValue<double>(), doc))),
        FieldKind.ShownArea => ShowPower(value.GetValue<double>(), 2, "²", doc),
        FieldKind.ShownVolume => ShowPower(value.GetValue<double>(), 3, "³", doc),
        FieldKind.Number => value.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture),
        FieldKind.Scale => string.Join(", ", value.AsArray().Select(v => v!.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture))),
        FieldKind.Percent => value.GetValue<double>().ToString("0.###", CultureInfo.CurrentCulture) + "%",
        FieldKind.Angle => value.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture) + "°",
        FieldKind.EdgeSlopes => EdgeSlopeText.Of(value),
        FieldKind.Level or FieldKind.Section or FieldKind.SectionLineStyle or FieldKind.PlanViewStyle or FieldKind.SectionViewStyle =>
            ChoicesIn(doc).FirstOrDefault(c => c.Value == value.GetValue<string>()).Label ?? "",
        FieldKind.Choice or FieldKind.ShownChoice => Choices.FirstOrDefault(c => c.Value == value.GetValue<string>()).Label ?? value.GetValue<string>(),
        FieldKind.Toggle => value.GetValue<bool>() ? "Yes" : "No",
        _ => value.GetValue<string>(),
    };

    /// <summary>What an automatic value is now, as far as that is the same for all objects.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="settings">The settings of each object.</param>
    /// <param name="scale">How many times larger the objects are than their style, or null when that differs.</param>
    public string Automatic(RhinoDoc doc, IReadOnlyList<JsonObject> settings, double? scale)
    {
        string[] own = [.. settings.Select(s => Show(s[Automatically(Key)], doc)).Distinct()];
        if (own is [{ Length: > 0 } one])
        {
            return $"Automatic ({one})";
        }
        string?[] styles = [.. settings.Select(s => s["style"]?.GetValue<string>()).Distinct()];
        string? style = styles.Length == 1 ? styles[0] : null;
        IStyle? known = From is { } kind ? StyleStore.AllOf(doc, kind).FirstOrDefault(s => s.Name == style) : null;
        double? value = (Key, known) switch
        {
            ("height", LayerStyle wall) => wall.Height,
            ("cleanup_radius", LayerStyle wall) => wall.Thickness / 2,
            ("height", ProfileStyle column) => column.Height,
            (_, ProfileStyle) when settings.Select(s => MemberSizes.Of(doc, From!.Value, s)).Distinct().ToArray() is [var size] =>
                MemberSizes.Value(size, Key),
            ("width", WindowStyle window) => window.Width,
            ("height", WindowStyle window) => window.Height,
            ("height", RailingStyle railing) => railing.Height,
            ("height", CurtainWallStyle wall) => wall.Height,
            _ => null,
        };
        return value * scale is { } length ? $"Automatic ({ShowLength(length, doc)})" : "Automatic";
    }

    /// <summary>What the user typed as a value for the core.</summary>
    /// <returns>False when it cannot be read.</returns>
    public bool Read(string typed, RhinoDoc doc, out JsonNode? value)
    {
        typed = typed.Trim();
        if (Kind is FieldKind.Length or FieldKind.AutomaticLength or FieldKind.AutomaticCount or FieldKind.Percent or FieldKind.Angle or FieldKind.Toggle)
        {
            typed = typed.Replace('_', ' ').Trim();
        }
        if (Key == "cut_depth" && typed.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            value = 0.0;
            return true;
        }
        value = null;
        switch (Kind)
        {
            case FieldKind.Angle when Key == "angle_tolerance" && (typed.Length == 0 || typed.StartsWith("Auto", StringComparison.OrdinalIgnoreCase)):
                return true;
            case FieldKind.AutomaticLength or FieldKind.AutomaticCount when typed.Length == 0 || typed.StartsWith("Auto", StringComparison.OrdinalIgnoreCase):
                return true;
            case FieldKind.Whole:
                bool isWhole = int.TryParse(typed, NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out int whole);
                value = whole;
                return isWhole;
            case FieldKind.AutomaticCount:
                bool isCount = int.TryParse(typed, NumberStyles.None, CultureInfo.CurrentCulture, out int count);
                value = count;
                return isCount && count > 0;
            case FieldKind.Length or FieldKind.AutomaticLength:
                bool isLength = ReadLength(typed, doc, out double length);
                value = length;
                return isLength;
            case FieldKind.Position:
                bool isPlace = ReadPosition(typed, doc, out double[] place);
                value = Edits.Numbers(place);
                return isPlace;
            case FieldKind.Percent or FieldKind.Angle:
                bool isNumber = double.TryParse(typed.TrimEnd('%', '°', ' '), NumberStyles.Float, CultureInfo.CurrentCulture, out double number);
                value = number;
                return isNumber && double.IsFinite(number);
            case FieldKind.Number:
                bool isPlain = double.TryParse(typed, NumberStyles.Float, CultureInfo.CurrentCulture, out double plain);
                value = plain;
                return isPlain && double.IsFinite(plain) && plain > 0;
            case FieldKind.Scale:
                string[] parts = typed.Split(',', ';');
                double[] scales = new double[3];
                bool isScale = parts.Length is 2 or 3 && parts.Select((p, i) => double.TryParse(p, NumberStyles.Float, CultureInfo.CurrentCulture, out scales[i])).All(ok => ok);
                scales[2] = parts.Length == 2 ? 1 : scales[2];
                value = Edits.Numbers(scales);
                return isScale && scales.All(s => double.IsFinite(s) && s > 0);
            case FieldKind.Toggle:
                bool isYes = typed.StartsWith("Y", StringComparison.OrdinalIgnoreCase);
                value = isYes;
                return isYes || typed.StartsWith("N", StringComparison.OrdinalIgnoreCase);
            case var _ when IsChoice:
                (string Value, string Label)[] all = ChoicesIn(doc);
                value = all.FirstOrDefault(c => c.Label == typed || c.Value == typed).Value
                    ?? all.FirstOrDefault(c => Means(typed, c.Label)).Value;
                if (Kind == FieldKind.Profile && value is JsonValue named && named.GetValue<string>().Length == 0)
                {
                    value = null;
                    return true;
                }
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

    /// <summary>The X, Y and Z that the user typed, in metres.</summary>
    /// <returns>False when they cannot be read.</returns>
    private static bool ReadPosition(string typed, RhinoDoc doc, out double[] metres)
    {
        string[] parts = typed.Split(',', ';');
        metres = new double[3];
        for (int i = 0; i < 3 && parts.Length == 3; i++)
        {
            if (!ReadLength(parts[i], doc, out metres[i]))
            {
                return false;
            }
        }
        return parts.Length == 3;
    }

    /// <summary>A coordinate as Rhino writes those, with a point also where others write a comma, as commas stand between them.</summary>
    private static string ShowCoordinate(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>A length in the document's unit, written as Rhino writes lengths.</summary>
    public static string ShowLength(double metres, RhinoDoc doc) =>
        doc.FormatNumber(metres * Units.Of(doc).Scale, true, true);

    /// <summary>
    /// A length with all its digits, for a list where it is typed. Rhino shows fewer elsewhere, and a board of 12.5 mm
    /// is 0.0125 m.
    /// </summary>
    public static string ShowExactly(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.CurrentCulture)
        + " " + Unit(doc);

    /// <summary>
    /// An area or a volume in metres, or in feet in a file in inches, feet or the like. Nobody measures a room in square
    /// millimetres.
    /// </summary>
    private static string ShowPower(double metres, int power, string mark, RhinoDoc doc)
    {
        bool isImperial = doc.ModelUnitSystem is UnitSystem.Inches or UnitSystem.Feet or UnitSystem.Yards or UnitSystem.Miles or UnitSystem.Mils or UnitSystem.Microinches;
        double scale = isImperial ? RhinoMath.UnitScale(UnitSystem.Meters, UnitSystem.Feet) : 1;
        string digits = new('#', Math.Max(2, doc.ModelDistanceDisplayPrecision));
        return $"{(metres * Math.Pow(scale, power)).ToString($"0.{digits}", CultureInfo.CurrentCulture)} {(isImperial ? "ft" : "m")}{mark}";
    }

    private static string Unit(RhinoDoc doc) => doc.GetUnitSystemName(true, false, true, true);
}
