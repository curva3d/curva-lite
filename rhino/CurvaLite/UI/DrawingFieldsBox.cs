using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The own fields of the file that a drawing has, with a box for each value, below the settings of a drawing. A value typed here is
/// the drawing's own; an empty box gives back the starting value of the file. They show in the title as <c>%&lt;parameters["Name"]&gt;%</c>.
/// </summary>
internal sealed class DrawingFieldsBox : Panel
{
    private readonly TableLayout rows = new() { Padding = new Padding(8, 0, 8, 8), Spacing = new Size(0, 4) };
    private readonly Dictionary<string, TextBox> boxes = [];
    private readonly Label heading = new() { Text = "Fields", Font = SystemFonts.Bold() };
    private FieldDefinition[] shown = [];
    private RhinoDoc? doc;

    public DrawingFieldsBox() => Content = rows;

    /// <summary>The user typed a value. The value is null when the box was emptied.</summary>
    public event Action<string, JsonNode?>? Changed;

    /// <summary>The values in the boxes, by field name, for tests.</summary>
    internal IReadOnlyDictionary<string, string> Values => boxes.ToDictionary(p => p.Key, p => p.Value.Text);

    /// <summary>Type in the box of a field, as a person does.</summary>
    internal void Type(string name, string text)
    {
        boxes[name].Text = text;
        Commit(name);
    }

    /// <summary>Show the fields that drawings of this kind have, with the values of these drawings.</summary>
    /// <param name="document">The document.</param>
    /// <param name="of">The kind of the drawings: plan drawing or section drawing.</param>
    /// <param name="settings">The settings of each drawing.</param>
    public void Show(RhinoDoc document, string of, IReadOnlyList<JsonObject> settings)
    {
        doc = document;
        JsonObject list = Models.Find(document)?.Fields.Peek() as JsonObject ?? [];
        // The own fields of the styles of the drawings come first, then the fields of the file that are meant for this kind.
        IEnumerable<FieldDefinition> ofStyles = settings
            .SelectMany(s => FieldText.Definitions(s["drawing_style"]?["fields"] as JsonObject ?? []))
            .Where(d => d.Objects.Length == 0 || d.Objects.Contains(of));
        shown = [.. ofStyles.Concat(FieldText.Definitions(list).Where(d => d.Objects.Length == 0 || d.Objects.Contains(of)))
            .DistinctBy(d => d.Name, StringComparer.OrdinalIgnoreCase)];
        rows.Rows.Clear();
        boxes.Clear();
        Visible = shown.Length > 0;
        if (shown.Length == 0)
        {
            return;
        }
        rows.Rows.Add(heading);
        double unit = Units.Of(document).Scale;
        foreach (FieldDefinition def in shown)
        {
            string[] values = [.. settings.Select(s => FieldText.Show(FieldText.InFileUnits((s["fields"] as JsonObject)?[def.Name], def.Kind, unit))).Distinct()];
            TextBox box = new() { Text = values.Length == 1 ? values[0] : "", PlaceholderText = values.Length == 1 ? "" : "Varies", ToolTip = def.Description };
            string name = def.Name;
            box.LostFocus += (_, _) => Commit(name);
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Keys.Enter)
                {
                    Commit(name);
                }
            };
            boxes[name] = box;
            rows.Rows.Add(new TableRow(new Label { Text = def.Name, ToolTip = def.Description }, box));
        }
    }

    private void Commit(string name)
    {
        FieldDefinition? def = shown.FirstOrDefault(d => d.Name == name);
        if (def is null || doc is null)
        {
            return;
        }
        string text = boxes[name].Text.Trim();
        if (text.Length == 0)
        {
            Changed?.Invoke(name, null);
        }
        else if (Read(def.Kind, text, doc) is { } value)
        {
            Changed?.Invoke(name, value);
        }
        else
        {
            RhinoApp.WriteLine($"“{text}” is not a value for {name}.");
        }
    }

    /// <summary>What was typed as the core keeps it: lengths, areas and volumes in metres, in square metres and in cubic metres.</summary>
    internal static JsonNode? Read(string kind, string text, RhinoDoc doc)
    {
        double unit = Units.Of(doc).Scale;
        switch (kind)
        {
            case "text":
                return JsonValue.Create(text);
            case "boolean":
                return text.ToLowerInvariant() switch
                {
                    "yes" or "y" or "true" or "1" => JsonValue.Create(true),
                    "no" or "n" or "false" or "0" => JsonValue.Create(false),
                    _ => null,
                };
            case "integer":
                return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long whole) ? JsonValue.Create(whole) : null;
            case "length":
                return SettingField.ReadLength(text, doc, out double metres) ? JsonValue.Create(metres) : null;
            default:
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number))
                {
                    return null;
                }
                double factor = kind switch { "area" => unit * unit, "volume" => unit * unit * unit, _ => 1 };
                return JsonValue.Create(factor == 1 ? number : number / factor);
        }
    }
}
