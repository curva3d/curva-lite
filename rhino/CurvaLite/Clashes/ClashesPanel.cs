using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using CurvaLite.UI;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.Clashes;

/// <summary>A test in the list of the panel: its name, whether it runs, and how many clashes it has.</summary>
internal sealed class TestRow(ClashTest test, string state, int count)
{
    public ClashTest Test => test;

    /// <summary>Typed in the list, so it has a setter.</summary>
    public string Name { get; set; } = test.Name;

    public string State => state;

    public string Count => count.ToString();
}

/// <summary>A clash in the incident list. Volume is a number, so that the list sorts it by size.</summary>
internal sealed record ClashRow(Clash Clash, string Type, string Value, string SetA, string SetB);

/// <summary>
/// The Clashes panel: the clash tests on top, and the clashes that the selected test found below. It only shows
/// what the check found; the check itself runs in the background.
/// </summary>
[Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a60")]
public sealed class ClashesPanel : Panel
{
    private readonly GridView tests = new() { AllowMultipleSelection = false, ShowHeader = true, Height = 130 };
    private readonly GridView clashes = new() { AllowMultipleSelection = false, ShowHeader = true };
    private readonly ObservableCollection<TestRow> testRows = [];
    private readonly ObservableCollection<ClashRow> clashRows = [];
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 44 };
    private readonly Button play = new() { Text = "Play", ToolTip = "Run the selected test, or pause it" };
    private int sortColumn = -1;
    private bool sortDown;
    private string shown = "";

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public ClashesPanel()
    {
        MakeTests();
        MakeClashes();
        play.Click += (_, _) => TogglePlay();
        Content = new FittingPage(new TableLayout(
            ButtonRow.Flow(
                ButtonRow.Button("New clash test", NewTest, "Add a clash test, paused, with all objects on both sides"),
                ButtonRow.Button("Remove", Remove, "Take the selected test out of this list. It stays in the dialog"),
                ButtonRow.Button("Edit clash test", Edit, "Open the settings of the selected test"),
                ButtonRow.Button("Export test", Export, "Save the clashes of the selected test as CSV or XML"),
                play),
            tests,
            new TableRow(clashes) { ScaleHeight = true },
            message)
        { Spacing = new Size(6, 6), Padding = new Padding(8) }, 300);
        Load += (_, _) =>
        {
            RhinoApp.Idle += Follow;
            Follow(this, EventArgs.Empty);
        };
        UnLoad += (_, _) => Leave();
    }

    /// <summary>Closing the panel clears the colours it put on the model.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Leave();
        }
        base.Dispose(disposing);
    }

    private void Leave()
    {
        RhinoApp.Idle -= Follow;
        if (Doc is { } doc)
        {
            ClashActions.Show(doc, null);
        }
    }

    /// <summary>What the list of tests shows, for tests.</summary>
    internal IReadOnlyList<TestRow> Tests => testRows;

    /// <summary>What the incident list shows, for tests.</summary>
    internal IReadOnlyList<ClashRow> Incidents => clashRows;

    /// <summary>What the panel says below the lists, for tests.</summary>
    internal string Message => message.Text;

    private static RhinoDoc? Doc => RhinoDoc.ActiveDoc;

    private TestRow? Chosen => tests.SelectedItem as TestRow;

    private ClashRow? Picked => clashes.SelectedItem as ClashRow;

    /// <summary>Show the panel again when a test, a run or the active document changed. Rhino calls this when idle.</summary>
    internal void Follow(object? sender, EventArgs e)
    {
        RhinoDoc? doc = Doc;
        string key = doc is null ? "" : string.Join("|", doc.RuntimeSerialNumber, ClashService.Version(doc),
            JsonSerializer.Serialize(ClashTestStore.Load(doc)), string.Join(",", ClashTestStore.Load(doc).Select(t => ClashService.IsChecking(doc, t.Id))));
        if (key == shown)
        {
            return;
        }
        shown = key;
        Show(doc);
    }

    private void Show(RhinoDoc? doc)
    {
        Guid? keep = Chosen?.Test.Id;
        testRows.Clear();
        if (doc is not null)
        {
            foreach (ClashTest test in ClashTestStore.Load(doc).Where(t => t.InPanel))
            {
                testRows.Add(new TestRow(test, Status(doc, test), ClashService.Clashes(doc, test.Id).Count));
            }
        }
        int index = testRows.ToList().FindIndex(r => r.Test.Id == keep);
        if (testRows.Count > 0)
        {
            tests.SelectedRow = index >= 0 ? index : 0;
        }
        ShowClashes();
    }

    private static string Status(RhinoDoc doc, ClashTest test) =>
        ClashService.Failure(doc, test.Id) is not null ? "Failed" : test.Problem() is not null ? "Not ready" : ClashService.IsChecking(doc, test.Id) ? "Checking" : test.Running ? "Running" : "Paused";

    private void ShowClashes()
    {
        clashRows.Clear();
        RhinoDoc? doc = Doc;
        if (doc is null || Chosen is not { } row)
        {
            message.Text = "";
            play.Text = "Play";
            return;
        }
        foreach (Clash clash in ClashService.Clashes(doc, row.Test.Id))
        {
            clashRows.Add(new ClashRow(clash, clash.Kind, clash.Value.ToString("0.###"), clash.A.Name, clash.B.Name));
        }
        ApplySort();
        play.Text = row.Test.Running ? "Pause" : "Play";
        message.Text = ClashService.Failure(doc, row.Test.Id) is { } failure ? "The check failed: " + failure
            : row.Test.Problem() ?? (ClashService.IsChecking(doc, row.Test.Id) ? "Checking..." : $"{clashRows.Count} clashes.");
    }

    private void MakeTests()
    {
        tests.Columns.Add(new GridColumn
        {
            HeaderText = "Name", Editable = true, Width = 150,
            DataCell = new TextBoxCell { Binding = Binding.Property((TestRow r) => r.Name) },
        });
        tests.Columns.Add(new GridColumn { HeaderText = "State", Width = 70, DataCell = new TextBoxCell { Binding = Binding.Property((TestRow r) => r.State) } });
        tests.Columns.Add(new GridColumn { HeaderText = "Clashes", Width = 60, DataCell = new TextBoxCell { Binding = Binding.Property((TestRow r) => r.Count) } });
        tests.DataStore = testRows;
        tests.SelectionChanged += (_, _) => ShowClashes();
        tests.CellEdited += (_, e) => Rename(e.Item as TestRow);
    }

    private void MakeClashes()
    {
        string[] titles = ["Type", "Volume / distance", "Set A", "Set B"];
        Func<ClashRow, string>[] cells = [r => r.Type, r => r.Value, r => r.SetA, r => r.SetB];
        for (int i = 0; i < titles.Length; i++)
        {
            int column = i;
            clashes.Columns.Add(new GridColumn
            {
                HeaderText = titles[i], Sortable = true, Width = i == 1 ? 110 : 150,
                DataCell = new TextBoxCell { Binding = Binding.Delegate(cells[column]) },
            });
        }
        clashes.DataStore = clashRows;
        clashes.SelectionChanged += (_, _) => Highlight();
        clashes.CellDoubleClick += (_, _) => HighlightAndZoom();
        clashes.ColumnHeaderClick += (_, e) => SortBy(clashes.Columns.IndexOf(e.Column));
        clashes.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Escape && Doc is { } doc)
            {
                ClashActions.Show(doc, null);
            }
        };
        clashes.MouseDown += (_, e) => Press(e);
        clashes.ContextMenu = BuildMenu();
    }

    /// <summary>A right click works on the row under the cursor. A left click on an empty place clears the colours.</summary>
    private void Press(MouseEventArgs e)
    {
        int row = clashes.GetCellAt(e.Location) is { } cell ? cell.RowIndex : -1;
        if (row >= 0 && e.Buttons == MouseButtons.Alternate)
        {
            clashes.SelectedRow = row;
        }
        else if (row < 0 && e.Buttons == MouseButtons.Primary && Doc is { } doc)
        {
            ClashActions.Show(doc, null);
        }
    }

    private void SortBy(int column)
    {
        if (column < 0)
        {
            return;
        }
        sortDown = column == sortColumn && !sortDown;
        sortColumn = column;
        ApplySort();
    }

    /// <summary>Text sorts A to Z, and numbers by size. A header click sorts up, the next click down.</summary>
    private void ApplySort()
    {
        Func<ClashRow, IComparable> key = sortColumn switch
        {
            0 => r => r.Clash.Kind,
            1 => r => r.Clash.Value,
            2 => r => r.Clash.A.Name,
            3 => r => r.Clash.B.Name,
            _ => r => 0,
        };
        List<ClashRow> ordered = [.. (sortDown ? clashRows.OrderByDescending(key) : clashRows.OrderBy(key))];
        if (sortColumn < 0 || ordered.SequenceEqual(clashRows))
        {
            return;
        }
        clashRows.Clear();
        foreach (ClashRow row in ordered)
        {
            clashRows.Add(row);
        }
    }

    private void Highlight()
    {
        if (Doc is { } doc)
        {
            ClashActions.Show(doc, Picked?.Clash);
        }
    }

    private void HighlightAndZoom()
    {
        if (Doc is { } doc && Picked?.Clash is { } clash)
        {
            ClashActions.Show(doc, clash);
            ClashActions.Zoom(doc, clash.A, clash.B);
        }
    }

    private ContextMenu BuildMenu()
    {
        ContextMenu menu = new();
        Add(menu, "Select objects", c => ClashActions.Select(Doc!, c.A, c.B));
        Add(menu, "Zoom to clashing objects", c => ClashActions.Zoom(Doc!, c.A, c.B));
        Add(menu, "Show issue", c => ClashActions.Show(Doc!, c));
        Add(menu, "Show issue and zoom", c =>
        {
            ClashActions.Show(Doc!, c);
            ClashActions.Zoom(Doc!, c.A, c.B);
        });
        Add(menu, "Zoom to objects from set A", c => ClashActions.Zoom(Doc!, c.A));
        Add(menu, "Zoom to objects from set B", c => ClashActions.Zoom(Doc!, c.B));
        return menu;
    }

    /// <summary>A menu line that works on the clash of the row that is selected.</summary>
    private void Add(ContextMenu menu, string text, Action<Clash> act)
    {
        ButtonMenuItem item = new() { Text = text };
        item.Click += (_, _) =>
        {
            if (Doc is not null && Picked?.Clash is { } clash)
            {
                act(clash);
            }
        };
        menu.Items.Add(item);
    }

    private void NewTest()
    {
        if (Doc is not { } doc)
        {
            return;
        }
        int count = ClashTestStore.Load(doc).Count;
        ClashTestStore.Put(doc, new ClashTest { Name = $"Clash test {count + 1}" }, "New clash test");
        Follow(this, EventArgs.Empty);
    }

    private void Remove()
    {
        if (Doc is { } doc && Chosen is { } row)
        {
            ClashTestStore.Put(doc, row.Test with { InPanel = false }, "Remove clash test from panel");
            Follow(this, EventArgs.Empty);
        }
    }

    private void Edit()
    {
        if (Doc is { } doc && Chosen is { } row)
        {
            new ClashTestsDialog(doc, row.Test.Id).Show();
        }
    }

    private void Rename(TestRow? row)
    {
        if (Doc is { } doc && row is not null && row.Name.Trim().Length > 0)
        {
            ClashTestStore.Put(doc, row.Test with { Name = row.Name.Trim() }, "Rename clash test");
            Follow(this, EventArgs.Empty);
        }
    }

    private void TogglePlay()
    {
        if (Doc is { } doc && Chosen is { } row)
        {
            ClashService.SetRunning(doc, row.Test.Id, !row.Test.Running);
            Follow(this, EventArgs.Empty);
        }
    }

    private void Export()
    {
        if (Doc is not { } doc || Chosen is not { } row)
        {
            return;
        }
        Rhino.UI.SaveFileDialog dialog = new()
        {
            Title = "Export clash test",
            Filter = "CSV (*.csv)|*.csv|XML (*.xml)|*.xml",
            FileName = $"{row.Test.Name}.csv",
        };
        if (!dialog.ShowSaveDialog())
        {
            return;
        }
        IReadOnlyList<Clash> found = ClashService.Clashes(doc, row.Test.Id);
        try
        {
            ClashExport.Write(dialog.FileName, found);
            message.Text = $"Wrote {found.Count} clashes to {dialog.FileName}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            message.Text = $"The file could not be written: {e.Message}";
        }
    }
}
