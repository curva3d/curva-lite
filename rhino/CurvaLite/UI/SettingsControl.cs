using System.Text.Json.Nodes;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>Settings to read and change, in groups that fold: used before drawing and in the Properties panel.</summary>
internal sealed class SettingsControl : Panel
{
    private const string Varies = "Varies";
    private const int LabelWidth = 120;

    private readonly Dictionary<SettingField, Control> controls = [];
    private readonly Dictionary<SettingField, Label> labels = [];
    private readonly List<Fold> groups = [];
    private RhinoDoc? doc;
    private IReadOnlyList<JsonObject> shown = [];
    private double? shownScale;
    private bool isLoading;

    public SettingsControl(IReadOnlyList<SettingField> fields)
    {
        TableLayout all = new() { Padding = new Padding(8), Spacing = new Size(0, 6) };
        foreach (IGrouping<SettingGroup, SettingField> group in fields.GroupBy(f => SettingGroups.Of(f.Key)).OrderBy(g => g.Key))
        {
            Fold fold = new(group.Key.ToString(), Rows(group));
            fold.Folded += () => Folded?.Invoke();
            groups.Add(fold);
            all.Rows.Add(fold);
        }
        all.Rows.Add(null);
        Content = all;
    }

    /// <summary>The user folded or opened a group.</summary>
    public event Action? Folded;

    /// <summary>The groups, for tests.</summary>
    internal IReadOnlyList<Fold> Groups => groups;

    /// <summary>The user changed a setting. The value is in the core's units.</summary>
    public event Action<SettingField, JsonNode?>? Changed;

    /// <summary>Show settings. Where several objects differ, the control says so.</summary>
    /// <param name="document">The document.</param>
    /// <param name="settings">The settings of each object.</param>
    /// <param name="scale">How many times larger they are than their style, or null when that differs.</param>
    public void Show(RhinoDoc document, IReadOnlyList<JsonObject> settings, double? scale = 1)
    {
        (doc, shown, shownScale, isLoading) = (document, settings, scale, true);
        foreach ((SettingField field, Control control) in controls)
        {
            string[] values = [.. settings.Select(s => field.Show(s[field.Key], document)).Distinct()];
            string? value = values.Length == 1 ? values[0] : null;
            switch (control)
            {
                case TextBox box:
                    box.PlaceholderText = value is null ? Varies
                        : field.Kind is FieldKind.AutomaticLength or FieldKind.AutomaticCount ? field.Automatic(document, settings, scale) : "";
                    box.Text = value ?? "";
                    break;
                case Label note:
                    note.Text = value ?? Varies;
                    note.Visible = labels[field].Visible = note.Text.Length > 0;
                    break;
                case CheckBox check:
                    check.ThreeState = value is null;
                    check.Checked = value is null ? null : value == "Yes";
                    break;
                case DropDown list:
                    Fill(list, field.ChoicesIn(document));
                    list.SelectedIndex = list.Items.ToList().FindIndex(i => i.Text == value);
                    break;
            }
        }
        isLoading = false;
    }

    private void Show()
    {
        if (doc is not null)
        {
            Show(doc, shown, shownScale);
        }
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
            Show();
        }
    }

    private TableLayout Rows(IEnumerable<SettingField> fields)
    {
        TableLayout table = new() { Padding = new Padding(8, 4, 0, 4), Spacing = new Size(8, 4) };
        foreach (SettingField field in fields)
        {
            Control control = Make(field);
            controls[field] = control;
            // As wide in every group, so that the boxes stand below each other.
            Label label = new() { Text = field.Label, VerticalAlignment = VerticalAlignment.Center, Width = LabelWidth };
            labels[field] = label;
            table.Rows.Add(new TableRow(new TableCell(label), new TableCell(control, true)));
        }
        return table;
    }

    /// <summary>Put these choices in a list, unless it has them.</summary>
    private static void Fill(DropDown list, (string Value, string Label)[] choices)
    {
        if (!list.Items.Select(i => i.Key).SequenceEqual(choices.Select(c => c.Value)))
        {
            list.Items.Clear();
            list.Items.AddRange(choices.Select(c => new ListItem { Text = c.Label, Key = c.Value }));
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
            case FieldKind.ShownChoice or FieldKind.ShownLength or FieldKind.ShownArea or FieldKind.ShownVolume:
                return new TextBox { ReadOnly = true };
            case FieldKind.Note:
                return new Label { Wrap = WrapMode.Word, Width = 200 };
            case var _ when field.IsChoice:
                DropDown list = new();
                // The styles or levels can have changed since this was shown.
                list.DropDownOpening += (_, _) => Show();
                list.SelectedIndexChanged += (_, _) =>
                {
                    if (!isLoading && list.SelectedIndex >= 0)
                    {
                        Changed?.Invoke(field, list.SelectedKey);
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