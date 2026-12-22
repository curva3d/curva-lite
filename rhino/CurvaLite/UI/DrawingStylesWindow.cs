using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>How a value of a style is shown and typed.</summary>
internal enum StyleValue
{
    Text,

    /// <summary>A length in metres in the core, in the units of the file here.</summary>
    Length,

    /// <summary>A number, or nothing for no value.</summary>
    OptionalNumber,
    Number,
    Toggle,
    Choice,

    /// <summary>Yes, no, or nothing for "no override".</summary>
    OptionalToggle,
}

/// <summary>One value of a style: where it is in the core's text, and how it is shown.</summary>
internal sealed record StyleField(string[] Path, string Label, StyleValue Kind, params (string Value, string Label)[] Choices)
{
    /// <summary>The key of the value.</summary>
    public string Key => string.Join('.', Path);
}

/// <summary>
/// The window with the styles of section lines, plan drawings or section drawings: the list on the left, the values of the
/// chosen style on the right. Every change goes through the core, which refuses what cannot be used. OK writes the list as
/// one undo step, Cancel leaves everything as it was.
/// </summary>
internal sealed class DrawingStylesWindow : Dialog<bool>
{
    private static readonly (string, string)[] Sides = [("left", "Left"), ("centre", "Centre"), ("right", "Right")];

    private static readonly StyleField[] Looks =
    [
        new(["layer"], "Layer", StyleValue.Text),
        new(["visible"], "Visible", StyleValue.Toggle),
        new(["colour"], "Colour (#rrggbb)", StyleValue.Text),
        new(["line_type"], "Line type", StyleValue.Text),
        new(["print_colour"], "Print colour (#rrggbb)", StyleValue.Text),
        new(["print_width"], "Print width (mm)", StyleValue.OptionalNumber),
        new(["annotation_style"], "Annotation style", StyleValue.Text),
        new(["text_height"], "Text height", StyleValue.Length),
        new(["alignment"], "Text alignment", StyleValue.Choice, Sides),
    ];

    /// <summary>The values of a style of section lines.</summary>
    internal static readonly StyleField[] SectionFields =
    [
        .. Looks.Take(4),
        new(["line_type_scale"], "Line type scale", StyleValue.Number),
        .. Looks.Skip(4),
        new(["arrow"], "Arrow", StyleValue.Choice,
            ("none", "None"), ("triangle", "Triangle"), ("arrow", "Arrow"), ("ribbon_upright", "Ribbon, upright"),
            ("ribbon_level", "Ribbon, level"), ("line", "Line"), ("circle", "Circle"), ("block", "Block")),
        new(["arrow_size"], "Arrow size", StyleValue.Length),
        new(["arrow_offset"], "Arrow offset", StyleValue.Length),
        new(["filled"], "Filled", StyleValue.Toggle),
        new(["mirrored"], "Mirrored (block)", StyleValue.Toggle),
        new(["block"], "Block", StyleValue.Text),
        new(["start_text"], "Text at the start", StyleValue.Text),
        new(["end_text"], "Text at the end", StyleValue.Text),
    ];

    /// <summary>The values of a style of plan drawings or section drawings.</summary>
    internal static readonly StyleField[] DrawingFields =
    [
        .. Looks,
        new(["seen", "colour"], "Beyond the cut: colour", StyleValue.Text),
        new(["seen", "line_type"], "Beyond the cut: line type", StyleValue.Text),
        new(["seen", "print_width"], "Beyond the cut: print width (mm)", StyleValue.OptionalNumber),
        new(["cut", "outline_visible"], "Cut: outline", StyleValue.OptionalToggle),
        new(["cut", "colour"], "Cut: outline colour", StyleValue.Text),
        new(["cut", "line_type"], "Cut: outline line type", StyleValue.Text),
        new(["cut", "print_width"], "Cut: outline print width (mm)", StyleValue.OptionalNumber),
        new(["cut", "print_colour"], "Cut: print colour", StyleValue.Text),
    ];

    private readonly RhinoDoc doc;
    private readonly StylesOf of;
    private readonly double unit;
    private readonly ListBox list = new() { Size = new Size(180, 300) };
    private readonly TextBox name = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 40 };
    private readonly Dictionary<string, Action<JsonNode?>> shows = [];
    private readonly Dictionary<string, Control> controls = [];
    private readonly StyleField[] fields;
    private JsonObject now;
    private bool isLoading;

    public DrawingStylesWindow(RhinoDoc doc, StylesOf of)
    {
        (this.doc, this.of) = (doc, of);
        unit = Units.Of(doc).Scale;
        fields = of == StylesOf.Section ? SectionFields : DrawingFields;
        now = StyleLists.After(doc, of, null);
        Title = $"{of.Words()} styles";
        Padding = new Padding(12);
        Resizable = true;
        list.SelectedIndexChanged += (_, _) => Show();
        name.LostFocus += (_, _) => Set(["name"], name.Text);
        TableLayout rows = new() { Spacing = new Size(6, 4) };
        rows.Rows.Add(new TableRow(new Label { Text = "Name" }, new TableCell(name, true)));
        foreach (StyleField field in fields)
        {
            rows.Rows.Add(new TableRow(new Label { Text = field.Label }, new TableCell(Make(field), true)));
        }
        FieldList = new FieldEditor(new StyleFieldSource(
            Models.For(doc), of switch { StylesOf.Section => "section line", StylesOf.Plan => "plan drawing", _ => "section drawing" },
            () => isLoading || Current is not { } style ? null : (JsonObject?)style["fields"]?.DeepClone() ?? [],
            fields => ChangeFields(fields)));
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(true);
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(false);
        TableLayout left = new(
            new TableRow(list) { ScaleHeight = true },
            ButtonRow.Of(ButtonRow.Button("New", New), ButtonRow.Button("Duplicate", Duplicate), ButtonRow.Button("Delete", Delete)))
        { Spacing = new Size(6, 6) };
        Content = new TableLayout(
            new TableRow(new TableCell(left), new TableCell(Tabs(rows), true))
            { ScaleHeight = true },
            new TableRow(new TableCell(), new TableCell(ButtonRow.Of(null, ok, AbortButton))))
        { Spacing = new Size(12, 8) };
        Fill(0);
    }

    /// <summary>What it tells the user, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The tab with the own fields of the style, for tests.</summary>
    internal FieldEditor FieldList { get; }

    /// <summary>The values that can be changed.</summary>
    internal StyleField[] Fields => fields;

    /// <summary>The styles now, whole.</summary>
    internal JsonObject[] Known => StyleLists.All(doc, of, now);

    /// <summary>The style that is shown.</summary>
    internal JsonObject? Current => list.SelectedIndex >= 0 && list.SelectedIndex < Known.Length ? Known[list.SelectedIndex] : null;

    /// <summary>Whether a value can be changed for the style that is shown. A fill does not belong to every arrow.</summary>
    internal bool IsEnabled(string key) => controls.TryGetValue(key, out Control? c) && c.Enabled;

    internal void New() => Do(new JsonObject { ["do"] = "add", ["style"] = Fresh() }, Known.Length);

    internal void Duplicate()
    {
        if (Current?["name"]?.GetValue<string>() is { } style)
        {
            Do(new JsonObject { ["do"] = "duplicate", ["name"] = style }, Known.Length);
        }
    }

    internal void Delete()
    {
        if (Current?["name"]?.GetValue<string>() is { } style)
        {
            JsonArray used = new([.. StyleLists.Used(doc, of).Select(u => (JsonNode)u)]);
            Do(new JsonObject { ["do"] = "delete", ["name"] = style, ["used"] = used }, Math.Max(0, list.SelectedIndex - 1));
        }
    }

    internal void Select(string style) => list.SelectedIndex = Math.Max(0, Array.FindIndex(Known, s => s["name"]!.GetValue<string>() == style));

    /// <summary>Change one value of the style that is shown. Distances are in metres.</summary>
    internal void Set(string[] path, JsonNode? value)
    {
        if (isLoading || Current is not { } style)
        {
            return;
        }
        if (path is ["name"] && value?.GetValue<string>() == style["name"]?.GetValue<string>())
        {
            return;
        }
        JsonObject next = (JsonObject)style.DeepClone();
        JsonObject at = next;
        foreach (string step in path.SkipLast(1))
        {
            at = at[step] as JsonObject ?? (JsonObject)(at[step] = new JsonObject());
        }
        at[path[^1]] = value?.DeepClone();
        Do(new JsonObject { ["do"] = "change", ["name"] = style["name"]!.GetValue<string>(), ["style"] = next }, list.SelectedIndex);
    }

    /// <summary>A value as the user would type it for a field, in the units of the file.</summary>
    internal void Type(string key, string text)
    {
        StyleField field = fields.First(f => f.Key == key);
        Set(field.Path, Read(field, text));
    }

    /// <summary>Write the list as one undo step, when it changed.</summary>
    internal void Write()
    {
        if (now.ToJsonString() == StyleLists.After(doc, of, null).ToJsonString())
        {
            return;
        }
        uint record = doc.BeginUndoRecord($"{of.Words()} styles");
        try
        {
            StyleLists.Write(doc, of, now);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
    }

    private TabControl Tabs(TableLayout rows) => new()
    {
        Pages =
        {
            new TabPage { Text = "Style", Content = new Scrollable { Content = new TableLayout(rows, message) }, Padding = new Padding(6) },
            new TabPage { Text = "Fields", Content = FieldList, Padding = new Padding(6) },
        },
    };

    /// <summary>Give the style that is shown these fields. Answers why not, or null.</summary>
    private string? ChangeFields(JsonObject fields)
    {
        message.Text = "";
        Set(["fields"], fields);
        return message.Text.Length == 0 ? null : message.Text;
    }

    private JsonNode Fresh()
    {
        JsonObject first = (JsonObject)Known[0].DeepClone();
        first["name"] = "New style";
        return first;
    }

    private void Do(JsonObject edit, int select)
    {
        try
        {
            now = JsonNode.Parse(NativeCore.Call(new JsonObject
            {
                ["do"] = "drawing_styles",
                ["of"] = of.Key(),
                ["saved"] = now.DeepClone(),
                ["edit"] = edit,
            }).GetRawText())!.AsObject();
            message.Text = "";
        }
        catch (CoreException e)
        {
            message.Text = e.Message;
        }
        Fill(select);
    }

    private void Fill(int selected)
    {
        isLoading = true;
        list.Items.Clear();
        list.Items.AddRange(Known.Select(s => new ListItem { Text = s["name"]!.GetValue<string>() }));
        list.SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, Known.Length - 1));
        isLoading = false;
        Show();
    }

    private void Show()
    {
        if (isLoading || Current is not { } style)
        {
            return;
        }
        isLoading = true;
        name.Text = style["name"]!.GetValue<string>();
        foreach (StyleField field in fields)
        {
            shows[field.Key](Value(style, field.Path));
        }
        if (of == StylesOf.Section)
        {
            string arrow = style["arrow"]?.GetValue<string>() ?? "triangle";
            controls["filled"].Enabled = arrow is not ("line" or "none" or "block");
            controls["mirrored"].Enabled = arrow == "block";
            controls["block"].Enabled = arrow == "block";
            controls["arrow_offset"].Enabled = arrow is "triangle" or "arrow" or "ribbon_upright" or "ribbon_level";
        }
        isLoading = false;
        FieldList.Refresh();
    }

    private static JsonNode? Value(JsonObject style, string[] path)
    {
        JsonNode? at = style;
        foreach (string step in path)
        {
            at = at?[step];
        }
        return at;
    }

    private Control Make(StyleField field)
    {
        Control control;
        switch (field.Kind)
        {
            case StyleValue.Toggle:
                CheckBox box = new();
                box.CheckedChanged += (_, _) => Set(field.Path, box.Checked == true);
                shows[field.Key] = v => box.Checked = v?.GetValue<bool>() ?? false;
                control = box;
                break;
            case StyleValue.Choice or StyleValue.OptionalToggle:
                (string Value, string Label)[] choices = field.Kind == StyleValue.Choice ? field.Choices
                    : [("", "No override"), ("true", "Shown"), ("false", "Hidden")];
                DropDown drop = new();
                drop.Items.AddRange(choices.Select(c => new ListItem { Text = c.Label, Key = c.Value }));
                drop.SelectedIndexChanged += (_, _) => Set(field.Path, Read(field, drop.SelectedKey ?? ""));
                shows[field.Key] = v => drop.SelectedKey = v is null ? ""
                    : v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : v.ToJsonString();
                control = drop;
                break;
            default:
                TextBox text = new();
                text.LostFocus += (_, _) => Set(field.Path, Read(field, text.Text));
                shows[field.Key] = v => text.Text = Showing(field, v);
                control = text;
                break;
        }
        controls[field.Key] = control;
        return control;
    }

    private string Showing(StyleField field, JsonNode? v) => v is null ? "" : field.Kind switch
    {
        StyleValue.Length => (v.GetValue<double>() * unit).ToString("0.######", CultureInfo.CurrentCulture),
        StyleValue.Number or StyleValue.OptionalNumber => v.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture),
        _ => v.GetValue<string>(),
    };

    private JsonNode? Read(StyleField field, string typed)
    {
        typed = typed.Trim();
        switch (field.Kind)
        {
            case StyleValue.Length or StyleValue.Number or StyleValue.OptionalNumber:
                if (typed.Length == 0 && field.Kind == StyleValue.OptionalNumber)
                {
                    return null;
                }
                if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.CurrentCulture, out double number)
                    && !double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    message.Text = $"“{typed}” is no number.";
                    return Value(Current!, field.Path)?.DeepClone();
                }
                return field.Kind == StyleValue.Length ? number / unit : number;
            case StyleValue.OptionalToggle:
                return typed.Length == 0 ? null : typed == "true";
            case StyleValue.Choice:
                return typed;
            default:
                return typed;
        }
    }
}
