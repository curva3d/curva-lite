using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>
/// The steps that make or change a table style, as docs/behaviour/35-table-windows.md says: the name, the kinds of objects, the columns, and
/// the quantity with the columns that must be equal for objects to share a row. It answers the style, or null when it was cancelled.
/// </summary>
internal sealed class TableWizard : Dialog<TableStyle?>
{
    private const string Quantity = "quantity";
    private static readonly string[] StepNames = ["Name", "Objects", "Columns", "Quantity"];

    private readonly IReadOnlyCollection<string> usedNames;
    private readonly TableStyle? old;
    private readonly Panel page = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 40 };
    private readonly Label preview = new() { Wrap = WrapMode.Word };
    private readonly Button back = new() { Text = "Back" };
    private readonly Button next = new() { Text = "Next" };
    private readonly TextBox nameBox = new();
    private readonly CheckBoxList kindList = new() { Orientation = Orientation.Vertical };
    private readonly List<TableColumn> columns = [];
    private readonly GridView columnGrid = new() { Size = new Size(380, 150), AllowMultipleSelection = false };
    private readonly System.Collections.ObjectModel.ObservableCollection<TableColumnRow> rows = [];
    private readonly DropDown showsList = new() { ToolTip = "What the selected column shows for each object" };
    private readonly CheckBox quantityBox = new() { Text = "A column with the quantity of the objects of each row" };
    private readonly CheckBoxList shareList = new() { Orientation = Orientation.Vertical };

    private string name = "";
    private int step;
    private bool isShowing;
    private bool hasQuantity;
    private HashSet<string> kinds = [];
    private HashSet<string> shared = [];

    /// <param name="used">The names of the styles that exist already, apart from the one that is changed.</param>
    /// <param name="existing">The style to change, or null for a new one.</param>
    public TableWizard(IReadOnlyCollection<string> used, TableStyle? existing)
    {
        (usedNames, old) = (used, existing);
        Title = existing is null ? "New table style" : $"Table style “{existing.Name}”, step by step";
        Padding = new Padding(12);
        MinimumSize = new Size(520, 380);
        back.Click += (_, _) => Back();
        next.Click += (_, _) => Next();
        Button cancel = new() { Text = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        AbortButton = cancel;
        nameBox.TextChanged += (_, _) => name = nameBox.Text;
        kindList.Items.AddRange(ValueCodes.Kinds.Select(k => new ListItem { Key = k.Code, Text = k.Name }));
        kindList.SelectedKeysChanged += (_, _) => kinds = [.. kindList.SelectedKeys];
        columnGrid.DataStore = rows;
        MakeColumnGrid();
        showsList.Items.AddRange(ValueCodes.OfColumns.Select(c => new ListItem { Key = c.Name, Text = c.Name }));
        columnGrid.SelectionChanged += (_, _) => ShowChosen();
        showsList.SelectedKeyChanged += (_, _) =>
        {
            if (!isShowing && showsList.SelectedKey is { } chosen)
            {
                SetShows(columnGrid.SelectedRow, chosen);
            }
        };
        quantityBox.CheckedChanged += (_, _) => SetQuantity(quantityBox.Checked == true);
        shareList.SelectedKeysChanged += (_, _) => shared = [.. shareList.SelectedKeys];
        Content = new TableLayout(
            new TableRow(new TableCell(page, true)) { ScaleHeight = true },
            new TableRow(new TableCell(preview, true)),
            new TableRow(new TableCell(message, true)),
            new TableRow(new TableCell(ButtonRow.Of(null, back, next, cancel), true)))
        { Spacing = new Size(10, 8) };
        if (existing is not null)
        {
            StartFrom(existing);
        }
        ShowStep(0);
    }

    /// <summary>The step that is shown, from 1, for tests.</summary>
    internal int Step => step + 1;

    /// <summary>What it tells the user, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>What the table will look like, for tests.</summary>
    internal string Preview => preview.Text;

    /// <summary>The columns chosen so far, without the quantity column, for tests.</summary>
    internal IReadOnlyList<TableColumn> Columns => columns;

    /// <summary>The name that was typed.</summary>
    internal string Name => name.Trim();

    /// <summary>The kinds that are ticked, for tests.</summary>
    internal IEnumerable<string> Kinds => kinds;

    /// <summary>The titles that are ticked for sharing, for tests.</summary>
    internal IEnumerable<string> Shared => shared;

    /// <summary>Whether the table has a quantity column, for tests.</summary>
    internal bool WithQuantity => hasQuantity;

    internal void SetName(string text) => nameBox.Text = name = text;

    /// <summary>Tick or untick a kind of object, by its key.</summary>
    internal void Tick(string kind, bool isOn)
    {
        kinds = isOn ? [.. kinds, kind] : [.. kinds.Where(k => k != kind)];
        kindList.SelectedKeys = kinds;
    }

    /// <summary>Add a column. It shows a value by its plain name from the list.</summary>
    internal void AddColumn(string title, string shows)
    {
        columns.Add(new TableColumn(title, ValueCodes.CodeOf(shows), [], false, false, "none", ""));
        ShowColumns();
    }

    /// <summary>Choose what a column shows, by its plain name.</summary>
    internal void SetShows(int index, string shows)
    {
        if (index >= 0 && index < columns.Count && columns[index].Value != ValueCodes.CodeOf(shows))
        {
            columns[index] = columns[index] with { Value = ValueCodes.CodeOf(shows) };
            ShowColumns();
            columnGrid.SelectedRow = index;
        }
    }

    /// <summary>Select a column and choose what it shows from the list, as a user does, for tests.</summary>
    internal void ChooseShows(int index, string shows)
    {
        columnGrid.SelectedRow = index;
        showsList.SelectedKey = shows;
    }

    private void ShowChosen()
    {
        isShowing = true;
        int index = columnGrid.SelectedRow;
        showsList.Enabled = index >= 0 && index < columns.Count;
        showsList.SelectedKey = showsList.Enabled ? ValueCodes.NameOf(columns[index].Value) : null;
        isShowing = false;
    }

    internal void RemoveColumn(int index)
    {
        if (index >= 0 && index < columns.Count)
        {
            shared.Remove(columns[index].Title);
            columns.RemoveAt(index);
            ShowColumns();
        }
    }

    internal void MoveColumn(int index, int by)
    {
        if (index >= 0 && index < columns.Count && index + by >= 0 && index + by < columns.Count)
        {
            (columns[index], columns[index + by]) = (columns[index + by], columns[index]);
            ShowColumns();
            columnGrid.SelectedRow = index + by;
        }
    }

    /// <summary>Whether there is a column with the quantity. Without it no rows are shared.</summary>
    internal void SetQuantity(bool isOn)
    {
        hasQuantity = isOn;
        if (!isOn)
        {
            shared.Clear();
        }
        ShowShare();
        ShowPreview();
    }

    /// <summary>Tick or untick a column for sharing, by its title.</summary>
    internal void Share(string title, bool isOn)
    {
        if (!hasQuantity)
        {
            return;
        }
        shared = isOn ? [.. shared, title] : [.. shared.Where(t => t != title)];
        shareList.SelectedKeys = shared;
        ShowPreview();
    }

    /// <summary>Go to the next step, or say what is missing. The last step finishes.</summary>
    internal void Next()
    {
        message.Text = "";
        if (Problem(step) is { } problem)
        {
            message.Text = problem;
            return;
        }
        if (step == StepNames.Length - 1)
        {
            Close(Made());
            return;
        }
        ShowStep(step + 1);
    }

    internal void Back()
    {
        message.Text = "";
        if (step > 0)
        {
            ShowStep(step - 1);
        }
    }

    /// <summary>The style that the steps describe.</summary>
    internal TableStyle Made()
    {
        TableColumn[] all = [.. columns];
        if (hasQuantity && !all.Any(c => c.Value == Quantity))
        {
            // The column that the style had stays as it was, and where it was: last, or at its place.
            int had = Array.FindIndex(old?.Columns ?? [], c => c.Value == Quantity);
            int at = had < 0 || had == old!.Columns.Length - 1 ? all.Length : Math.Min(had, all.Length);
            all = [.. all[..at], had < 0 ? new TableColumn("Quantity", Quantity, [], false, false, "none", "") : old!.Columns[had], .. all[at..]];
        }
        int[] group = hasQuantity
            ? [.. shared.Select(t => Array.FindIndex(all, c => c.Title == t)).Where(i => i >= 0).Order()]
            : [];
        // A sort by a column that the style no longer has is left out.
        SortKey[] sort = [.. (old?.Sort ?? []).Select(k => k with { Column = NowAt(k.Column, all) }).Where(k => k.Column >= 0)];
        return new TableStyle(Name, [.. kinds.Order()], all, sort, group, old?.TextHeight ?? 2.5, old?.LineColour ?? "#000000", old?.Font, old?.AnnotationStyle)
        {
            Attributes = old?.Attributes,
        };
    }

    /// <summary>Where a column of the old style is now, or -1. One with a new title is known by its place.</summary>
    private int NowAt(int was, TableColumn[] all)
    {
        if (old is null || was >= old.Columns.Length)
        {
            return -1;
        }
        int same = Array.FindIndex(all, c => c.Title == old.Columns[was].Title);
        bool isRenamed = same < 0 && all.Length == old.Columns.Length && !old.Columns.Any(c => c.Title == all[was].Title);
        return isRenamed ? was : same;
    }

    private string? Problem(int at) => at switch
    {
        0 when name.Trim().Length == 0 => "The style needs a name.",
        0 when usedNames.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase) => $"There is already a style named “{name.Trim()}”.",
        1 when kinds.Count == 0 => "Tick at least one kind of object.",
        2 when columns.Count == 0 => "Add at least one column.",
        2 when columns.Any(c => c.Title.Trim().Length == 0) => "Every column needs a title.",
        2 when columns.Select(c => c.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count() != columns.Count => "Two columns have the same title.",
        _ => null,
    };

    private void StartFrom(TableStyle style)
    {
        name = style.Name;
        nameBox.Text = name;
        kinds = [.. style.Kinds];
        kindList.SelectedKeys = kinds;
        columns.AddRange(style.Columns.Where(c => c.Value != Quantity));
        hasQuantity = style.Columns.Any(c => c.Value == Quantity);
        quantityBox.Checked = hasQuantity;
        shared = [.. style.Group.Where(g => g < style.Columns.Length).Select(g => style.Columns[g].Title).Where(t => columns.Any(c => c.Title == t))];
    }

    private void ShowStep(int to)
    {
        step = to;
        page.Content = to switch
        {
            0 => Labelled("Name of the style", nameBox),
            1 => Labelled("Which kinds of objects does the table list?", kindList),
            2 => ColumnStep(),
            _ => QuantityStep(),
        };
        Title = $"{(old is null ? "New table style" : $"Table style “{old.Name}”")}, step {to + 1} of {StepNames.Length}: {StepNames[to]}";
        next.Text = to == StepNames.Length - 1 ? "Finish" : "Next";
        back.Enabled = to > 0;
        ShowPreview();
    }

    private static Control Labelled(string text, Control control) =>
        new TableLayout(new TableRow(new Label { Text = text }), new TableRow(control) { ScaleHeight = true }) { Spacing = new Size(6, 6) };

    private Control ColumnStep()
    {
        ShowColumns();
        return new TableLayout(
            new TableRow(new Label { Text = "Columns. Give each a title and choose what it shows." }),
            new TableRow(columnGrid) { ScaleHeight = true },
            new TableRow(new TableLayout(new TableRow(new Label { Text = "The selected column shows", VerticalAlignment = VerticalAlignment.Center }, new TableCell(showsList, true))) { Spacing = new Size(6, 0) }),
            new TableRow(ButtonRow.Of(
                ButtonRow.Button("Add", () => AddColumn(UniqueTitle(), "Name")),
                ButtonRow.Button("Remove", () => RemoveColumn(columnGrid.SelectedRow)),
                ButtonRow.Button("Up", () => MoveColumn(columnGrid.SelectedRow, -1)),
                ButtonRow.Button("Down", () => MoveColumn(columnGrid.SelectedRow, 1)))))
        { Spacing = new Size(6, 6) };
    }

    private Control QuantityStep()
    {
        ShowShare();
        return new TableLayout(
            new TableRow(quantityBox),
            new TableRow(new Label { Text = "Objects share a row when these columns are the same:" }),
            new TableRow(shareList) { ScaleHeight = true })
        { Spacing = new Size(6, 6) };
    }

    private string UniqueTitle()
    {
        for (int i = columns.Count + 1; ; i++)
        {
            string title = $"Column {i}";
            if (!columns.Any(c => c.Title == title))
            {
                return title;
            }
        }
    }

    private void ShowColumns()
    {
        rows.Clear();
        foreach (TableColumn column in columns)
        {
            rows.Add(new TableColumnRow(column, ColumnEdited));
        }
        ShowPreview();
    }

    /// <summary>A cell of the column list was changed.</summary>
    private void ColumnEdited()
    {
        if (rows.Count == columns.Count)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                columns[i] = rows[i].Column;
            }
            ShowPreview();
        }
    }

    private void ShowShare()
    {
        shareList.Items.Clear();
        shareList.Items.AddRange(columns.Select(c => new ListItem { Key = c.Title, Text = c.Title }));
        shared = [.. shared.Where(t => columns.Any(c => c.Title == t))];
        shareList.SelectedKeys = shared;
        shareList.Enabled = hasQuantity;
    }

    private void MakeColumnGrid()
    {
        columnGrid.Columns.Add(new GridColumn
        {
            HeaderText = "Title", Editable = true, Width = 140, Sortable = false,
            DataCell = new TextBoxCell { Binding = Binding.Property((TableColumnRow r) => r.Title) },
        });
        columnGrid.Columns.Add(new GridColumn
        {
            HeaderText = "Shows", Editable = false, Width = 200, Sortable = false,
            DataCell = new TextBoxCell { Binding = Binding.Property((TableColumnRow r) => r.Shows) },
        });
    }

    /// <summary>The header of the table as it will be, and how rows are shared.</summary>
    private void ShowPreview()
    {
        string[] titles = [.. columns.Select(c => c.Title), .. hasQuantity ? ["Quantity"] : Array.Empty<string>()];
        string heads = titles.Length == 0 ? "no columns yet" : string.Join(" | ", titles);
        string sharing = hasQuantity && shared.Count > 0 ? $" Rows are shared by {string.Join(", ", shared.Order())}." : "";
        preview.Text = $"The table will show: {heads}.{sharing}";
    }
}
