using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the filters of a table: the levels, styles and layers whose objects it shows. A tick means shown, as in
/// VisualARQ. The table keeps what it leaves out, so that a level, style or layer that is added later is shown.
/// <c>Apply</c> shows the result and leaves the window open; <c>Cancel</c> goes back to the filters from before it opened.
/// It answers the settings to change, or null when the user cancels.
/// </summary>
internal sealed class TableFilters : Dialog<TableSettings?>
{
    private readonly CheckBoxList levels = new();
    private readonly CheckBoxList styles = new();
    private readonly CheckBoxList layers = new();
    private readonly TableSettings before;
    private readonly Action<TableSettings> apply;
    private bool isApplied, isDone;

    /// <param name="doc">The document.</param>
    /// <param name="settings">The table's settings now.</param>
    /// <param name="styleNames">The styles that objects have.</param>
    /// <param name="apply">Shows the settings in the table. It is also called to put the old ones back.</param>
    public TableFilters(RhinoDoc doc, TableSettings settings, IEnumerable<string> styleNames, Action<TableSettings> apply)
    {
        before = settings;
        this.apply = apply;
        Title = $"Filters of {settings.Name}";
        Padding = new Padding(12);
        Resizable = true;
        Level[] all = LevelStore.Find(doc)?.List.Buildings.SelectMany(b => b.Levels).ToArray() ?? [];
        Fill(levels, all.Select(l => (l.Id.ToString(), l.Name)), settings.Levels.Select(l => l.ToString()));
        Fill(styles, styleNames.Select(s => (s, s)), settings.Styles);
        Fill(layers, doc.Layers.Where(l => !l.IsDeleted).Select(l => (l.FullPath, l.FullPath)), settings.Layers);
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) =>
        {
            isDone = true;
            Close(Current());
        };
        // Closing the window with its corner is Cancel.
        Closing += (_, _) => GoBack(false);
        Button use = new() { Text = "Apply" };
        use.Click += (_, _) => Use();
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => GoBack(true);
        DefaultButton = ok;
        Scrollable Box(CheckBoxList list) => new() { Content = list, Size = new Size(180, 220) };
        Content = new TableLayout(
            new Label { Text = "Show the objects that are on the ticked levels, have the ticked styles and are on the ticked layers." },
            new TableRow(new TableLayout(new TableRow(
                new TableCell(new TableLayout(new Label { Text = "Levels" }, Box(levels))),
                new TableCell(new TableLayout(new Label { Text = "Styles" }, Box(styles))),
                new TableCell(new TableLayout(new Label { Text = "Layers" }, Box(layers))))) { Spacing = new Size(8, 0) }) { ScaleHeight = true },
            ButtonRow.Of(null, ok, use, AbortButton))
        { Spacing = new Size(6, 8) };
    }

    /// <summary>The settings that the ticks say: what is not ticked is left out.</summary>
    internal TableSettings Current() => before with
    {
        Levels = [.. NotTicked(levels).Select(Guid.Parse)],
        Styles = [.. NotTicked(styles)],
        Layers = [.. NotTicked(layers)],
    };

    /// <summary>What the Apply button does.</summary>
    internal void Use()
    {
        apply(Current());
        isApplied = true;
    }

    /// <summary>What the Cancel button does: the filters of before, also when Apply showed others.</summary>
    internal void GoBack(bool close)
    {
        if (isApplied && !isDone)
        {
            apply(before);
        }
        isDone = true;
        if (close)
        {
            Close(null);
        }
    }

    /// <summary>The ticks, for a test that works the window without a screen.</summary>
    internal void Tick(string list, string key, bool isShown)
    {
        CheckBoxList chosen = list switch { "levels" => levels, "styles" => styles, _ => layers };
        chosen.SelectedKeys = isShown ? chosen.SelectedKeys.Append(key).Distinct().ToArray() : chosen.SelectedKeys.Where(k => k != key).ToArray();
    }

    private static IEnumerable<string> NotTicked(CheckBoxList list) =>
        list.Items.Select(i => i.Key).Where(k => !list.SelectedKeys.Contains(k));

    private static void Fill(CheckBoxList list, IEnumerable<(string Key, string Text)> items, IEnumerable<string> leftOut)
    {
        list.Orientation = Orientation.Vertical;
        ListItem[] all = [.. items.Select(i => new ListItem { Key = i.Key, Text = i.Text })];
        list.Items.AddRange(all);
        list.SelectedKeys = all.Select(i => i.Key).Except(leftOut);
    }
}
