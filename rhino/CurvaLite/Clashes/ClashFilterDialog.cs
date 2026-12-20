using CurvaLite.UI;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.Clashes;

/// <summary>
/// The Clash Selection Filter window: tick kinds, layers or levels. Ticks in one tab are alternatives; the three tabs
/// must all match. Nothing ticked in a tab means no filter there.
/// </summary>
internal sealed class ClashFilterDialog : Dialog
{
    private readonly List<CheckBox> types = [];
    private readonly List<CheckBox> layers = [];
    private readonly List<CheckBox> levels = [];
    private readonly Button ok = new() { Text = "OK" };
    private readonly Button cancel = new() { Text = "Cancel" };

    /// <summary>Whether OK was pressed.</summary>
    public bool Accepted { get; private set; }

    /// <summary>The ticks, when Accepted.</summary>
    public (List<string> Types, List<string> Layers, List<string> Levels) Chosen { get; private set; } = ([], [], []);

    /// <param name="doc">The document, for its layers and levels.</param>
    /// <param name="set">The set whose filters are shown, ticked as it is now.</param>
    public ClashFilterDialog(RhinoDoc doc, ClashSet set)
    {
        Title = "Clash selection filter";
        Resizable = true;
        IEnumerable<string> kinds = Enum.GetValues<CurvaLite.ObjectKind>().Where(k => k != CurvaLite.ObjectKind.Table).Select(k => k.Words()).Append("Solid");
        IEnumerable<string> layerNames = doc.Layers.Where(l => !l.IsDeleted).Select(l => l.FullPath).Order();
        IEnumerable<string> levelNames = ClashObjects.Gather(doc).Select(o => o.Level).Where(l => l.Length > 0).Distinct().Order();
        TabControl tabs = new();
        tabs.Pages.Add(new TabPage { Text = "Type", Content = Ticks(kinds, set.Types, types) });
        tabs.Pages.Add(new TabPage { Text = "Layer", Content = Ticks(layerNames, set.Layers, layers) });
        tabs.Pages.Add(new TabPage { Text = "Level", Content = Ticks(levelNames, set.Levels, levels) });
        ok.Click += (_, _) => Accept();
        cancel.Click += (_, _) => Close();
        DefaultButton = ok;
        AbortButton = cancel;
        Content = new TableLayout(
            tabs,
            ButtonRow.Flow(ok, cancel))
        { Spacing = new Eto.Drawing.Size(6, 6), Padding = new Padding(8) };
        Size = new Eto.Drawing.Size(360, 420);
    }

    private static Scrollable Ticks(IEnumerable<string> items, List<string> ticked, List<CheckBox> into)
    {
        StackLayout list = new() { Spacing = 2 };
        foreach (string item in items)
        {
            CheckBox box = new() { Text = item, Checked = ticked.Contains(item) };
            into.Add(box);
            list.Items.Add(box);
        }
        return new Scrollable { Content = list, Border = BorderType.None };
    }

    private void Accept()
    {
        Chosen = (Pick(types), Pick(layers), Pick(levels));
        Accepted = true;
        Close();
    }

    private static List<string> Pick(List<CheckBox> boxes) => [.. boxes.Where(b => b.Checked == true).Select(b => b.Text)];
}
