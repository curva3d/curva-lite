using System.Collections.ObjectModel;
using System.Globalization;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window for several levels at once, or sub-levels of a level. A list shows the names and elevations that OK would
/// make, and changes while the values change. Elevations that a level of the building has already are red.
/// </summary>
internal sealed class AddLevelsWindow : Dialog<bool>
{
    /// <summary>A line of the list.</summary>
    internal sealed record Line(string Name, string Elevation, bool Clashes);

    private readonly RhinoDoc doc;
    private readonly LevelList list;
    private readonly AddLevelsWindowValues start;
    private readonly TextBox count = new(), name = new(), first = new(), height = new(), cut = new(), top = new(), bottom = new(), from = new();
    private readonly DropDown direction = new() { DataStore = new[] { "Up", "Down" }, SelectedIndex = 0 };
    private readonly ObservableCollection<Line> lines = [];
    private readonly Label message = new() { TextColor = Colors.Firebrick };

    /// <summary>Make the window.</summary>
    /// <param name="doc">The document, for its unit.</param>
    /// <param name="list">The levels of the file.</param>
    /// <param name="start">The building, the level that these are inside of, and the starting values.</param>
    public AddLevelsWindow(RhinoDoc doc, LevelList list, AddLevelsWindowValues start)
    {
        (this.doc, this.list, this.start) = (doc, list, start);
        Title = start.Parent is null ? "Add levels" : "Add sub-levels";
        Resizable = true;
        Content = Build();
        (count.Text, name.Text, first.Text) = (start.Count.ToString(CultureInfo.CurrentCulture), start.NameFormat, start.FirstNumber.ToString(CultureInfo.CurrentCulture));
        (height.Text, cut.Text, top.Text, bottom.Text, from.Text) =
            (Show(start.Height), Show(start.CutPlaneHeight), Show(start.TopOffset), Show(start.BottomOffset), Show(start.StartElevation));
        foreach (TextBox box in new[] { count, name, first, height, cut, top, bottom, from })
        {
            box.TextChanged += (_, _) => Refresh();
        }
        direction.SelectedIndexChanged += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>The names and elevations in the list, for tests.</summary>
    internal IReadOnlyList<Line> Lines => lines;

    /// <summary>What the window says, or null when something in it cannot be read. <see cref="Message"/> says what.</summary>
    internal AddLevelsWindowValues? Values { get; private set; }

    /// <summary>Why the values cannot be used, or empty.</summary>
    internal string Message => message.Text;

    internal TextBox Count => count;

    internal TextBox NameFormat => name;

    internal TextBox FirstNumber => first;

    internal TextBox HeightBox => height;

    internal TextBox StartElevation => from;

    internal DropDown Direction => direction;

    /// <summary>Press OK: the values with ids for all the levels, or null when they cannot be used.</summary>
    internal AddLevelsWindowValues? Confirm()
    {
        Refresh();
        return Values?.WithIds();
    }

    private string Show(double metres) => SettingField.ShowExactly(metres, doc);

    private Control Build()
    {
        GridView grid = new() { DataStore = lines, ShowHeader = true, Height = 180 };
        grid.Columns.Add(new GridColumn { HeaderText = "Name", DataCell = new TextBoxCell { Binding = Binding.Property((Line l) => l.Name) }, Width = 160 });
        grid.Columns.Add(new GridColumn { HeaderText = "Elevation", DataCell = new TextBoxCell { Binding = Binding.Property((Line l) => l.Elevation) }, Width = 110 });
        grid.CellFormatting += (_, e) =>
        {
            if (e.Item is Line { Clashes: true })
            {
                e.ForegroundColor = Colors.Firebrick;
            }
        };
        Button ok = new() { Text = "OK" };
        Button cancel = new() { Text = "Cancel" };
        ok.Click += (_, _) =>
        {
            if (Confirm() is { } values)
            {
                Values = values;
                Close(true);
            }
        };
        cancel.Click += (_, _) => Close(false);
        DefaultButton = ok;
        AbortButton = cancel;
        TableLayout form = new() { Spacing = new Size(6, 6), Padding = new Padding(10) };
        void Row(string label, Control box) => form.Rows.Add(new TableRow(new Label { Text = label, VerticalAlignment = VerticalAlignment.Center }, box));
        Row("Number of levels", count);
        Row("Name (%<startNumber>% is the number)", name);
        Row("First number", first);
        Row("Height", height);
        Row("Cut plane height", cut);
        Row("Top offset", top);
        Row("Bottom offset", bottom);
        Row("Direction", direction);
        Row("Start elevation", from);
        form.Rows.Add(new TableRow(grid) { ScaleHeight = true });
        form.Rows.Add(new TableRow(message));
        form.Rows.Add(new TableRow(ButtonRow.Of(null, ok, cancel)));
        return form;
    }

    /// <summary>Read the boxes and make the list again.</summary>
    private void Refresh()
    {
        lines.Clear();
        Values = null;
        message.Text = "";
        if (!int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) || number is < 1 or > 200)
        {
            message.Text = "The number of levels must be between 1 and 200.";
            return;
        }
        if (!long.TryParse(first.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out long firstNumber))
        {
            message.Text = "The first number must be a whole number.";
            return;
        }
        double[] lengths = new double[5];
        string[] titles = ["height", "cut plane height", "top offset", "bottom offset", "start elevation"];
        TextBox[] boxes = [height, cut, top, bottom, from];
        for (int i = 0; i < boxes.Length; i++)
        {
            if (!SettingField.ReadLength(boxes[i].Text ?? "", doc, out lengths[i]))
            {
                message.Text = $"The {titles[i]} is not a length.";
                return;
            }
        }
        AddLevelsWindowValues values = (start with
        {
            Count = number, NameFormat = name.Text ?? "", FirstNumber = firstNumber, Height = lengths[0], CutPlaneHeight = lengths[1],
            TopOffset = lengths[2], BottomOffset = lengths[3], StartElevation = lengths[4], IsDown = direction.SelectedIndex == 1,
        }).WithIds();
        try
        {
            foreach (PlannedLevel level in CoreSession.AddLevelsPlan(list, values.ToJson()))
            {
                lines.Add(new Line(level.Name, Show(level.Elevation), level.Clashes));
            }
            Values = values;
        }
        catch (CoreException e)
        {
            message.Text = e.Message;
        }
    }
}
