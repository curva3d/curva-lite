using System.Collections.ObjectModel;
using CurvaLite.UI;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.Clashes;

/// <summary>
/// The Clash tests window: the tests on the left, and the settings of the chosen one on the right. Each change is saved
/// at once, as one undo step, and the panel shows it. The window stays open while Rhino works.
/// </summary>
internal sealed class ClashTestsDialog : Form
{
    private readonly RhinoDoc doc;
    private readonly GridView list = new() { AllowMultipleSelection = false, ShowHeader = false, Width = 190, Height = 300 };
    private readonly ObservableCollection<TestRow> rows = [];
    private readonly TextBox name = new();
    private readonly TextBox description = new();
    private readonly CheckBox hard = new() { Text = "Hard clash" };
    private readonly NumericStepper tolerance = new() { DecimalPlaces = 3, MinValue = 0 };
    private readonly CheckBox soft = new() { Text = "Soft clash" };
    private readonly NumericStepper clearance = new() { DecimalPlaces = 3, MinValue = 0 };
    private readonly ClashSetEditor setA;
    private readonly ClashSetEditor setB;
    private bool loading;

    /// <param name="doc">The document whose tests are shown.</param>
    /// <param name="select">The test to choose at first, or null for the first one.</param>
    public ClashTestsDialog(RhinoDoc doc, Guid? select = null)
    {
        this.doc = doc;
        setA = new ClashSetEditor(doc, "Selection A", f => Change(t => t with { A = f(t.A) }), () => Current?.A ?? new ClashSet());
        setB = new ClashSetEditor(doc, "Selection B", f => Change(t => t with { B = f(t.B) }), () => Current?.B ?? new ClashSet());
        Title = "Clash tests";
        Resizable = true;
        list.Columns.Add(new GridColumn { HeaderText = "Name", DataCell = new TextBoxCell { Binding = Binding.Property((TestRow r) => r.Name) } });
        list.DataStore = rows;
        list.SelectionChanged += (_, _) => ShowChosen();
        name.LostFocus += (_, _) => RenameChosen();
        description.LostFocus += (_, _) => Change(t => t with { Description = description.Text });
        hard.CheckedChanged += (_, _) => Change(t => t with { Hard = hard.Checked == true });
        tolerance.ValueChanged += (_, _) => Change(t => t with { Tolerance = tolerance.Value });
        soft.CheckedChanged += (_, _) => Change(t => t with { Soft = soft.Checked == true });
        clearance.ValueChanged += (_, _) => Change(t => t with { Clearance = clearance.Value });
        Content = new TableLayout(
            new TableRow(
                new TableLayout(
                    ButtonRow.Flow(
                        ButtonRow.Button("New", New, "Add a clash test"),
                        ButtonRow.Button("Delete", Delete, "Delete the chosen test"),
                        ButtonRow.Button("Rename", () => name.Focus(), "Type the name of the chosen test")),
                    list),
                new TableLayout(
                    new Label { Text = "Name" }, name,
                    new Label { Text = "Description" }, description,
                    hard, new TableRow(new Label { Text = "Tolerance (volume)" }, tolerance),
                    soft, new TableRow(new Label { Text = "Clearance (distance)" }, clearance),
                    new TableRow(setA.View, setB.View)) { Spacing = new Size(6, 6) }))
            { Spacing = new Size(8, 8), Padding = new Padding(8) };
        Size = new Size(760, 480);
        Reload(select);
    }

    /// <summary>The test that the window shows, or null when there is none.</summary>
    private ClashTest? Current => list.SelectedItem is TestRow row ? ClashTestStore.Load(doc).FirstOrDefault(t => t.Id == row.Test.Id) : null;

    private void Reload(Guid? select)
    {
        Guid? keep = select ?? (list.SelectedItem as TestRow)?.Test.Id;
        rows.Clear();
        foreach (ClashTest test in ClashTestStore.Load(doc))
        {
            rows.Add(new TestRow(test, "", 0));
        }
        int index = rows.ToList().FindIndex(r => r.Test.Id == keep);
        if (rows.Count > 0)
        {
            list.SelectedRow = index >= 0 ? index : 0;
        }
        ShowChosen();
    }

    private void ShowChosen()
    {
        ClashTest? test = Current;
        loading = true;
        name.Text = test?.Name ?? "";
        description.Text = test?.Description ?? "";
        hard.Checked = test?.Hard ?? false;
        tolerance.Value = test?.Tolerance ?? 0;
        soft.Checked = test?.Soft ?? false;
        clearance.Value = test?.Clearance ?? 0;
        setA.Show(test?.A ?? new ClashSet());
        setB.Show(test?.B ?? new ClashSet());
        loading = false;
        foreach (Control control in new Control[] { name, description, hard, tolerance, soft, clearance })
        {
            control.Enabled = test is not null;
        }
    }

    private void RenameChosen()
    {
        if (name.Text.Trim().Length > 0)
        {
            Change(t => t with { Name = name.Text.Trim() }, "Rename clash test");
        }
    }

    /// <summary>Save a change of the chosen test, and start it again when it runs.</summary>
    private void Change(Func<ClashTest, ClashTest> edit, string undo = "Change clash test")
    {
        if (loading || Current is not { } test)
        {
            return;
        }
        ClashTest next = edit(test);
        if (next == test)
        {
            return;
        }
        ClashTestStore.Put(doc, next, undo);
        if (next.Running || test.Running)
        {
            ClashService.Refresh(doc);
        }
        Reload(next.Id);
    }

    private void New()
    {
        ClashTest test = new() { Name = $"Clash test {ClashTestStore.Load(doc).Count + 1}" };
        ClashTestStore.Put(doc, test, "New clash test");
        Reload(test.Id);
    }

    private void Delete()
    {
        if (Current is not { } test)
        {
            return;
        }
        if (MessageBox.Show($"Delete the clash test \"{test.Name}\"? Its clashes are lost. Undo brings it back.", MessageBoxButtons.YesNo) != DialogResult.Yes)
        {
            return;
        }
        ClashService.Drop(doc, test.Id);
        ClashTestStore.Delete(doc, test.Id);
        Reload(null);
    }
}
