using System.Text.Json.Nodes;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>A list of settings to read and change: used before drawing and in the Properties panel.</summary>
internal sealed class SettingsControl : Panel
{
    private const string Varies = "Varies";

    private readonly Dictionary<SettingField, Control> controls = [];
    private RhinoDoc? doc;
    private IReadOnlyList<JsonObject> shown = [];
    private bool isLoading;

    public SettingsControl(ObjectKind kind)
    {
        TableLayout table = new() { Padding = new Padding(8), Spacing = new Size(8, 4) };
        foreach (SettingField field in SettingField.Of(kind))
        {
            Control control = Make(field);
            controls[field] = control;
            Label label = new() { Text = field.Label, VerticalAlignment = VerticalAlignment.Center };
            table.Rows.Add(new TableRow(new TableCell(label), new TableCell(control, true)));
        }
        table.Rows.Add(null);
        Content = table;
    }

    /// <summary>The user changed a setting. The value is in the core's units.</summary>
    public event Action<SettingField, JsonNode?>? Changed;

    /// <summary>Show settings. Where several objects differ, the control says so.</summary>
    /// <param name="document">The document.</param>
    /// <param name="settings">The settings of each object.</param>
    /// <param name="scale">How many times larger they are than their style, or null when that differs.</param>
    public void Show(RhinoDoc document, IReadOnlyList<JsonObject> settings, double? scale = 1)
    {
        (doc, shown, isLoading) = (document, settings, true);
        foreach ((SettingField field, Control control) in controls)
        {
            string[] values = [.. settings.Select(s => field.Show(s[field.Key], document)).Distinct()];
            string? value = values.Length == 1 ? values[0] : null;
            switch (control)
            {
                case TextBox box:
                    box.PlaceholderText = value is null ? Varies : field.Kind == FieldKind.AutomaticLength ? field.Automatic(document, scale) : "";
                    box.Text = value ?? "";
                    break;
                case CheckBox check:
                    check.ThreeState = value is null;
                    check.Checked = value is null ? null : value == "Yes";
                    break;
                case DropDown list:
                    list.SelectedIndex = Array.FindIndex(field.Choices, c => c.Label == value);
                    break;
            }
        }
        isLoading = false;
    }

    /// <summary>The control of a setting, for tests.</summary>
    internal Control Control(string key) => controls.First(c => c.Key.Key == key).Value;

    /// <summary>Take over what is typed in a box, as Enter does.</summary>
    internal void Commit(SettingField field, TextBox box)
    {
        if (isLoading || doc is null)
        {
            return;
        }
        string[] before = [.. shown.Select(s => field.Show(s[field.Key], doc)).Distinct()];
        bool untouched = before.Length == 1 ? box.Text == before[0] : box.Text.Length == 0;
        if (untouched)
        {
            return;
        }
        if (field.Read(box.Text, doc, out JsonNode? value))
        {
            Changed?.Invoke(field, value);
        }
        else
        {
            RhinoApp.WriteLine($"“{box.Text}” is not a value for {field.Label}.");
            Show(doc, shown);
        }
    }

    private Control Make(SettingField field)
    {
        switch (field.Kind)
        {
            case FieldKind.Toggle:
                CheckBox check = new();
                check.CheckedChanged += (_, _) =>
                {
                    if (!isLoading && check.Checked is { } isOn)
                    {
                        Changed?.Invoke(field, isOn);
                    }
                };
                return check;
            case FieldKind.Choice:
                DropDown list = new();
                list.Items.AddRange(field.Choices.Select(c => new ListItem { Text = c.Label, Key = c.Value }));
                list.SelectedIndexChanged += (_, _) =>
                {
                    if (!isLoading && list.SelectedIndex >= 0)
                    {
                        Changed?.Invoke(field, field.Choices[list.SelectedIndex].Value);
                    }
                };
                return list;
            default:
                TextBox box = new();
                box.LostFocus += (_, _) => Commit(field, box);
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Keys.Enter)
                    {
                        Commit(field, box);
                        e.Handled = true;
                    }
                };
                return box;
        }
    }
}