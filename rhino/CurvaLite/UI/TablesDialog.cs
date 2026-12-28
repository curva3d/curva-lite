using System.Collections.ObjectModel;
using System.Globalization;
using SortKey = CurvaLite.Core.SortKey;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the table styles: the kinds of objects, the columns, how rows are sorted and shared, and how the table
/// looks. Columns are named by their title where the others refer to them.
/// </summary>
internal sealed partial class TablesDialog : ValuesWindow<TableStyle>
{
    private readonly GridView grid = new() { Size = new Size(560, 180), AllowMultipleSelection = false };
    private readonly ObservableCollection<TableColumnRow> rows = [];

    public TablesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddText("kinds", "Kinds", s => string.Join(", ", s.Kinds), (s, v) => s with { Kinds = [.. Words(v).Distinct()] },
            ValueCodes.Kinds, (text, code) => text.Trim().Length > 0 ? $"{text}, {code}" : code);
        AddToggle("show_total", "Show total row", s => s.ShowTotal, (s, v) => s with { ShowTotal = v });
        AddText("sort", "Sort by", s => string.Join(", ", s.Sort.Select(k => Header(s, k.Column) + (k.Descending ? " down" : ""))), Sort);
        AddText("group", "Share rows by", s => string.Join(", ", s.Group.Select(c => Header(s, c))),
            (s, v) => s with { Group = [.. Words(v).Select(t => Column(s, t))] });
        AddNumber("text_height", "Text height (mm)", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        string[] fonts = [.. Eto.Drawing.Fonts.AvailableFontFamilies.Select(f => f.Name).Order()];
        AddChoice("font", "Font", fonts.Select(name => new ProfileChoice(name, name, [])).Prepend(new ProfileChoice("", "Default (Arial)", [])),
            s => s.Font ?? "", (s, key) => s with { Font = key.Length == 0 ? null : key });
        AddChoice("annotation_style", "Rhino annotation style",
            AnnotationLook.Names(doc).Select(n => new ProfileChoice(n, n, [])).Prepend(new ProfileChoice("", "None", [])),
            s => s.AnnotationStyle ?? "", (s, key) => s with { AnnotationStyle = key.Length == 0 ? null : key });
        AddColour("line_colour", "Line colour", s => s.LineColour, (s, v) => s with { LineColour = v });
        MakeGrid();
        Fill(
            Table(),
            new Label { Text = "Columns. Choose what each shows from the list. Other kinds show something else, such as “space: area”." },
            new TableRow(grid) { ScaleHeight = true },
            CodeList("Value of the selected column...", ValueCodes.With(doc, ValueCodes.OfColumns), code => WithRow(i => ChooseValue(i, code))),
            ButtonRow.Of(
                ButtonRow.Button("Add", AddColumn), ButtonRow.Button("Remove", () => WithRow(RemoveColumn)),
                ButtonRow.Button("Up", () => WithRow(i => MoveColumn(i, -1))), ButtonRow.Button("Down", () => WithRow(i => MoveColumn(i, 1)))),
            MakeValueTab(),
            MakeLists());
    }

    /// <summary>How tests answer the steps instead of showing them.</summary>
    internal static Func<TableWizard, TableStyle?>? ShowSteps { get; set; }

    /// <inheritdoc/>
    protected override bool HasSteps => true;

    /// <inheritdoc/>
    protected override IStyle? Steps(IStyle? existing)
    {
        string[] others = [.. Draft.Styles.Select(s => s.Name).Where(n => n != existing?.Name)];
        using TableWizard wizard = new(others, existing as TableStyle);
        return ShowSteps is { } test ? test(wizard) : wizard.ShowModal(this);
    }

    /// <summary>The columns that are shown, for tests.</summary>
    internal IReadOnlyList<TableColumnRow> Columns => rows;

    internal void AddColumn() => Arrange(all => all.Add(new TableColumn("Name", "name", [], false, false, "none", "")), rows.Count);

    /// <summary>Let a column show another value of every kind of object.</summary>
    internal void ChooseValue(int index, string code) => Arrange(all => all[index] = all[index] with { Value = code }, index);

    internal void RemoveColumn(int index) => Arrange(all => all.RemoveAt(index), Math.Min(index, rows.Count - 2));

    internal void MoveColumn(int index, int by)
    {
        if (index + by >= 0 && index + by < rows.Count)
        {
            Arrange(all => (all[index], all[index + by]) = (all[index + by], all[index]), index + by);
        }
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        rows.Clear();
        foreach (TableColumn column in Chosen?.Columns ?? [])
        {
            rows.Add(new TableColumnRow(column, ColumnsChanged));
        }
        ShowValueLines();
        ShowLists();
        SayWhatIsUnknown();
    }

    private static string[] Words(string text) => [.. text.Split(',').Select(w => w.Trim()).Where(w => w.Length > 0)];

    private static string Header(TableStyle style, int column) => column < style.Columns.Length ? style.Columns[column].Title : $"{column + 1}";

    /// <summary>A column by its title, or by its number from 1. One that is not there is refused by the core.</summary>
    private static int Column(TableStyle style, string title)
    {
        int found = Array.FindIndex(style.Columns, c => c.Title.Equals(title, StringComparison.CurrentCultureIgnoreCase));
        return found >= 0 ? found : int.TryParse(title, NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number - 1 : int.MaxValue;
    }

    private static TableStyle Sort(TableStyle style, string text) => style with
    {
        Sort = [.. Words(text).Select(word =>
        {
            string[] parts = word.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool down = parts.Length > 1 && parts[^1].Equals("down", StringComparison.OrdinalIgnoreCase);
            bool up = parts.Length > 1 && parts[^1].Equals("up", StringComparison.OrdinalIgnoreCase);
            string title = down || up ? string.Join(' ', parts[..^1]) : word;
            return new SortKey(Column(style, title), down);
        })],
    };

    private void Arrange(Action<List<TableColumn>> change, int selected)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        List<TableColumn> columns = [.. style.Columns];
        change(columns);
        bool done = TryChange(style, style with { Columns = [.. columns] });
        ShowStyle();
        if (done && selected >= 0)
        {
            grid.SelectedRow = selected;
        }
    }

    /// <summary>A cell was changed.</summary>
    private void ColumnsChanged()
    {
        if (IsLoading || Chosen is not { } style)
        {
            return;
        }
        if (!TryChange(style, style with { Columns = [.. rows.Select(r => r.Column)] }))
        {
            // The grid is still busy with the cell.
            Application.Instance.AsyncInvoke(ShowStyle);
            return;
        }
        SayWhatIsUnknown();
    }

    /// <summary>A code that no object knows gives an empty column, which is hard to understand.</summary>
    private void SayWhatIsUnknown()
    {
        string[] unknown = [.. rows.SelectMany(r => r.Column.ByKind.Values.Append(r.Column.Value)).Where(c => !ValueCodes.IsKnown(c)).Distinct()];
        if (unknown.Length > 0)
        {
            Say($"No object has {string.Join(" or ", unknown.Select(c => $"“{c}”"))}, so that stays empty. Choose a value from the list.");
        }
    }

    private void MakeGrid()
    {
        grid.DataStore = rows;
        GridColumn Column(string title, Cell cell, int width) =>
            new() { HeaderText = title, DataCell = cell, Editable = true, Width = width, Sortable = false };
        TextBoxCell Text(System.Linq.Expressions.Expression<Func<TableColumnRow, string>> value) => new() { Binding = Binding.Property(value) };
        CheckBoxCell Check(System.Linq.Expressions.Expression<Func<TableColumnRow, bool>> value) =>
            new() { Binding = Binding.Property(value).Convert(v => (bool?)v, v => v == true) };
        grid.Columns.Add(Column("Title", Text(r => r.Title), 100));
        grid.Columns.Add(Column(
            "Shows",
            ListCell.Of<TableColumnRow>(() => ValueCodes.OfColumns.Select(c => c.Name), r => r.Shows, (r, name) => r.Shows = name),
            140));
        grid.Columns.Add(Column("Other kinds", Text(r => r.Others), 140));
        grid.Columns.Add(Column("Unit", Check(r => r.Unit), 40));
        grid.Columns.Add(Column("Comma", Check(r => r.Comma), 50));
        grid.Columns.Add(Column(
            "Total", ListCell.Of<TableColumnRow>(() => TableColumnRow.Totals, r => r.Total, (r, name) => r.Total = name), 70));
        grid.Columns.Add(Column("Total text", Text(r => r.TotalText), 140));
        grid.Columns.Add(Column("Border", Check(r => r.TotalBorder), 50));
    }

    private void WithRow(Action<int> action)
    {
        if (grid.SelectedRow >= 0)
        {
            action(grid.SelectedRow);
        }
    }
}
