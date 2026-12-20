using System.Text.Json.Nodes;
using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>The window in which the user chooses which styles to write to a file or take from one: every kind, with its styles.</summary>
internal sealed class StylesChooser : Dialog<bool>
{
    private readonly List<(string Kind, CheckBox Box, List<CheckBox> Styles)> groups = [];

    /// <param name="title">What the window is for.</param>
    /// <param name="contents">The names of the styles, by the core's name of the kind.</param>
    /// <param name="only">The only kind to show, or null for all of them.</param>
    public StylesChooser(string title, IReadOnlyDictionary<string, string[]> contents, string? only = null)
    {
        Title = title;
        Padding = new Padding(12);
        Resizable = true;
        StackLayout stack = new() { Spacing = 4, Padding = new Padding(4) };
        foreach (ObjectKind kind in StyleStore.Kinds)
        {
            string key = kind.Key();
            if ((only is not null && only != key) || !contents.TryGetValue(key, out string[]? names) || names.Length == 0)
            {
                continue;
            }
            CheckBox all = new() { Text = kind.Words(), Checked = true };
            List<CheckBox> styles = [.. names.Select(n => new CheckBox { Text = n, Checked = true })];
            all.CheckedChanged += (_, _) => styles.ForEach(s => s.Checked = all.Checked);
            groups.Add((key, all, styles));
            stack.Items.Add(all);
            styles.ForEach(s => stack.Items.Add(new StackLayoutItem(new Panel { Content = s, Padding = new Padding(24, 0, 0, 0) })));
        }
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(true);
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(false);
        Content = new TableLayout(
            new TableRow(new Scrollable { Content = stack, Size = new Size(320, 340) }) { ScaleHeight = true },
            new TableRow(ButtonRow.Of(null, ok, AbortButton)))
        { Spacing = new Size(6, 8) };
    }

    /// <summary>What the user chose, or null when nothing is chosen.</summary>
    public JsonObject? Chosen()
    {
        JsonObject styles = [];
        foreach ((string kind, _, List<CheckBox> boxes) in groups)
        {
            string[] names = [.. boxes.Where(b => b.Checked == true).Select(b => b.Text)];
            if (names.Length > 0)
            {
                styles[kind] = new JsonArray([.. names.Select(n => JsonValue.Create(n))]);
            }
        }
        return styles.Count == 0 ? null : new JsonObject { ["styles"] = styles };
    }
}
