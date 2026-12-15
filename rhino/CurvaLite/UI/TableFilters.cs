using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the filters of a table: the levels, styles and layers whose objects it leaves out. It answers the
/// settings to change, or null when the user cancels.
/// </summary>
internal sealed class TableFilters : Dialog<TableSettings?>
{
    private readonly CheckBoxList levels = new();
    private readonly CheckBoxList styles = new();
    private readonly CheckBoxList layers = new();

    public TableFilters(RhinoDoc doc, TableSettings settings, IEnumerable<string> styleNames)
    {
        Title = $"Filters of {settings.Name}";
        Padding = new Padding(12);
        Resizable = true;
        Level[] all = LevelStore.Find(doc)?.List.Buildings.SelectMany(b => b.Levels).ToArray() ?? [];
        Fill(levels, all.Select(l => (l.Id.ToString(), l.Name)), settings.Levels.Select(l => l.ToString()));
        Fill(styles, styleNames.Select(s => (s, s)), settings.Styles);
        Fill(layers, doc.Layers.Where(l => !l.IsDeleted).Select(l => (l.FullPath, l.FullPath)), settings.Layers);
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(settings with
        {
            Levels = [.. levels.SelectedKeys.Select(Guid.Parse)],
            Styles = [.. styles.SelectedKeys],
            Layers = [.. layers.SelectedKeys],
        });
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(null);
        DefaultButton = ok;
        Scrollable Box(CheckBoxList list) => new() { Content = list, Size = new Size(180, 220) };
        Content = new TableLayout(
            new Label { Text = "Leave out the objects that are on these levels, have these styles or are on these layers." },
            new TableRow(new TableLayout(new TableRow(
                new TableCell(new TableLayout(new Label { Text = "Levels" }, Box(levels))),
                new TableCell(new TableLayout(new Label { Text = "Styles" }, Box(styles))),
                new TableCell(new TableLayout(new Label { Text = "Layers" }, Box(layers))))) { Spacing = new Size(8, 0) }) { ScaleHeight = true },
            ButtonRow.Of(null, ok, AbortButton))
        { Spacing = new Size(6, 8) };
    }

    private static void Fill(CheckBoxList list, IEnumerable<(string Key, string Text)> items, IEnumerable<string> chosen)
    {
        list.Orientation = Orientation.Vertical;
        list.Items.AddRange(items.Select(i => new ListItem { Key = i.Key, Text = i.Text }));
        list.SelectedKeys = chosen;
    }
}
