using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.Gh;

/// <summary>
/// The part of the Properties page of columns, beams, doors and windows that shows the parameters of a Grasshopper style: each input that objects may change, and
/// the numbers that the definition gives back, read only.
/// </summary>
internal sealed class GhValuesPanel : Panel
{
    private readonly TableLayout table = new() { Spacing = new Size(8, 4) };
    private bool isLoading;

    public GhValuesPanel() => Content = table;

    /// <summary>The user changed an input of the selected objects.</summary>
    public event Action<string, JsonNode>? Changed;

    /// <summary>What the rows show, as name and text, for tests.</summary>
    internal List<(string Name, string Text, bool IsReadOnly)> Rows { get; } = [];

    /// <summary>The controls of the rows, for tests.</summary>
    internal Dictionary<string, Control> Editors { get; } = [];

    private readonly Dictionary<string, Action> commits = [];

    /// <summary>Type a number in a row and leave the box, for tests.</summary>
    internal void Enter(string name, string text)
    {
        ((TextBox)Editors[name]).Text = text;
        commits[name]();
    }

    /// <summary>Show the parameters of these objects.</summary>
    /// <returns>False when they are not all of one Grasshopper style, so that there is nothing to show.</returns>
    public bool Show(RhinoDoc doc, IReadOnlyList<Tracked> columns)
    {
        isLoading = true;
        table.Rows.Clear();
        Rows.Clear();
        Editors.Clear();
        commits.Clear();
        try
        {
            (GhStyle Style, JsonObject Record)[] all = [.. columns.Select(Read).OfType<(GhStyle, JsonObject)>()];
            if (all.Length == 0 || all.Length != columns.Count || all.Any(a => a.Style.File != all[0].Style.File || a.Style.Inputs.Length != all[0].Style.Inputs.Length))
            {
                return false;
            }
            GhStyle style = all[0].Style;
            foreach (GhInput input in style.Listed.Where(i => i.Editable == "object"))
            {
                JsonNode?[] values = [.. all.Select(a => a.Record["values"]?[input.Name]?.DeepClone() ?? input.OfStyle.DeepClone())];
                bool same = values.Select(v => v!.ToJsonString()).Distinct().Count() == 1;
                AddInput(input, same ? values[0]! : null);
            }
            // The numbers of a door or window are lengths in the document's unit, as VisualARQ takes them.
            string unit = columns.All(c => c.Kind is ObjectKind.Door or ObjectKind.Window)
                ? " " + doc.GetUnitSystemName(true, false, true, true) : "";
            foreach (GhOutput output in style.Outputs.Where(o => o.Shown))
            {
                string[] texts = [.. columns.Select(c => GhShapes.Numbers(c).TryGetValue(output.Name, out double n) ? n.ToString(unit.Length > 0 ? "0.000" : "0.###", CultureInfo.InvariantCulture) + unit : "–").Distinct()];
                AddLine(output.Name, new Label { Text = texts.Length == 1 ? texts[0] : "Varies" }, true);
            }
            return Rows.Count > 0;
        }
        finally
        {
            isLoading = false;
        }
    }

    private static (GhStyle, JsonObject)? Read(Tracked tracked)
    {
        if (JsonNode.Parse(tracked.Record.Text) is not JsonObject record
            || new[] { "door_style", "style" }.Select(k => (record[k] as JsonObject)?["grasshopper"]).FirstOrDefault(n => n is not null) is not { } node)
        {
            return null;
        }
        return (node.Deserialize<GhStyle>(CoreSession.Names)!, record);
    }

    private void AddInput(GhInput input, JsonNode? value)
    {
        Control editor;
        string text;
        if (input.IsFlag)
        {
            CheckBox box = new() { Checked = value?.GetValue<bool>(), ThreeState = value is null };
            box.CheckedChanged += (_, _) => Raise(input.Name, JsonValue.Create(box.Checked == true)!);
            (editor, text) = (box, value is null ? "Varies" : value.GetValue<bool>() ? "Yes" : "No");
        }
        else if (input.IsList)
        {
            DropDown list = new();
            list.Items.AddRange((input.Items ?? []).Select((name, i) => new ListItem { Text = name, Key = i.ToString() }));
            list.SelectedIndex = value is null ? -1 : Math.Clamp((int)Math.Round(value.GetValue<double>()), 0, Math.Max(0, list.Items.Count - 1));
            list.SelectedIndexChanged += (_, _) =>
            {
                if (list.SelectedIndex >= 0)
                {
                    Raise(input.Name, JsonValue.Create((double)list.SelectedIndex)!);
                }
            };
            (editor, text) = (list, value is null ? "Varies" : input.Items?.ElementAtOrDefault(list.SelectedIndex) ?? "");
        }
        else
        {
            TextBox box = new() { Text = value is null ? "" : value.GetValue<double>().ToString("0.######", CultureInfo.InvariantCulture), PlaceholderText = value is null ? "Varies" : "" };
            void Commit()
            {
                if (double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    && double.IsFinite(number) && (value is null || number != value.GetValue<double>()))
                {
                    Raise(input.Name, JsonValue.Create(number)!);
                }
            }
            commits[input.Name] = Commit;
            box.LostFocus += (_, _) => Commit();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Keys.Enter)
                {
                    Commit();
                    e.Handled = true;
                }
            };
            (editor, text) = (box, box.Text);
        }
        AddLine(input.Name, editor, false, text);
    }

    private void Raise(string name, JsonNode value)
    {
        if (!isLoading)
        {
            Changed?.Invoke(name, value);
        }
    }

    private void AddLine(string name, Control control, bool isReadOnly, string? text = null)
    {
        table.Rows.Add(new TableRow(new TableCell(new Label { Text = name }), new TableCell(control, true)));
        Rows.Add((name, text ?? (control as Label)?.Text ?? "", isReadOnly));
        Editors[name] = control;
    }
}
