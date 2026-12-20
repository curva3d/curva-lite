using System.Collections.ObjectModel;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using SortKey = CurvaLite.Core.SortKey;

namespace CurvaLite.UI;

/// <summary>The lists of the table style window: how rows are sorted, and which columns must be equal for rows to be shared.</summary>
internal sealed partial class TablesDialog
{
    /// <summary>A line of the sort list: a column of the table and a direction.</summary>
    internal sealed class SortRow(Action changed)
    {
        public const string Up = "Up", Down = "Down";

        private string column = "";
        private string direction = Up;

        public string Column
        {
            get => column;
            set
            {
                column = value;
                changed();
            }
        }

        public string Direction
        {
            get => direction;
            set
            {
                direction = value;
                changed();
            }
        }

        /// <summary>The column as an object, as a list cell wants it.</summary>
        public object ColumnCell
        {
            get => Column;
            set => Column = value as string ?? Column;
        }

        /// <summary>The direction as an object, as a list cell wants it.</summary>
        public object DirectionCell
        {
            get => Direction;
            set => Direction = value as string ?? Direction;
        }

        /// <summary>Set without telling anyone.</summary>
        public void Load(string title, bool isDown) => (column, direction) = (title, isDown ? Down : Up);
    }

    private readonly GridView sortGrid = new() { Size = new Size(300, 90), AllowMultipleSelection = false };
    private readonly ObservableCollection<SortRow> sortRows = [];
    private readonly ComboBoxCell sortColumns = new();
    private readonly CheckBoxList sharing = new() { Orientation = Orientation.Horizontal };

    /// <summary>
    /// What is asked when a column is ticked for sharing and the table has no quantity column: whether to add one. A test
    /// answers for the user.
    /// </summary>
    internal Func<bool> AskForQuantity { get; set; } = () => MessageBox.Show(
        "Rows can only be shared when the table has a column that says how many objects there are. Add one?",
        "Share rows", MessageBoxButtons.YesNo, MessageBoxType.Question) == DialogResult.Yes;

    /// <summary>The lines of the sort list, for tests.</summary>
    internal IReadOnlyList<SortRow> Sorting => sortRows;

    /// <summary>The titles of the columns that are ticked for sharing, for tests.</summary>
    internal IEnumerable<string> Shared => sharing.SelectedKeys;

    private Control MakeLists()
    {
        sortGrid.DataStore = sortRows;
        sortGrid.Columns.Add(new GridColumn
        {
            HeaderText = "Sort by column", DataCell = sortColumns, Editable = true, Width = 160, Sortable = false,
        });
        sortGrid.Columns.Add(new GridColumn
        {
            HeaderText = "Direction",
            DataCell = new ComboBoxCell { DataStore = new[] { SortRow.Up, SortRow.Down }, Binding = Binding.Property((SortRow r) => r.DirectionCell) },
            Editable = true,
            Width = 80,
            Sortable = false,
        });
        sortColumns.Binding = Binding.Property((SortRow r) => r.ColumnCell);
        sharing.SelectedKeysChanged += (_, _) =>
        {
            if (!IsLoading)
            {
                ShareChanged();
            }
        };
        return new TableLayout(
            new Label { Text = "Sort the rows by these columns, the first one first." },
            new TableRow(sortGrid) { ScaleHeight = true },
            ButtonRow.Of(
                ButtonRow.Button("Add", AddSort), ButtonRow.Button("Remove", () => WithSort(RemoveSort)),
                ButtonRow.Button("Up", () => WithSort(i => MoveSort(i, -1))), ButtonRow.Button("Down", () => WithSort(i => MoveSort(i, 1)))),
            new Label { Text = "Objects share a row when these columns are equal." },
            sharing)
        { Spacing = new Size(6, 4) };
    }

    private void ShowLists()
    {
        string[] titles = [.. (Chosen?.Columns ?? []).Select(c => c.Title)];
        sortColumns.DataStore = titles;
        sortRows.Clear();
        foreach (SortKey key in Chosen?.Sort ?? [])
        {
            SortRow row = new(SortChanged);
            row.Load(key.Column < titles.Length ? titles[key.Column] : "", key.Descending);
            sortRows.Add(row);
        }
        sharing.Items.Clear();
        sharing.Items.AddRange(titles.Select(t => new ListItem { Key = t, Text = t }));
        sharing.SelectedKeys = (Chosen?.Group ?? []).Where(c => c < titles.Length).Select(c => titles[c]);
    }

    /// <summary>Add a line for the first column that is not sorted by yet.</summary>
    internal void AddSort()
    {
        if (Chosen is not { Columns.Length: > 0 } style)
        {
            return;
        }
        int next = Enumerable.Range(0, style.Columns.Length).FirstOrDefault(c => style.Sort.All(k => k.Column != c));
        TryChange(style, style with { Sort = [.. style.Sort, new SortKey(next, false)] });
        ShowStyle();
        sortGrid.SelectedRow = sortRows.Count - 1;
    }

    internal void RemoveSort(int index)
    {
        if (Chosen is { } style && index < style.Sort.Length)
        {
            TryChange(style, style with { Sort = [.. style.Sort.Where((_, i) => i != index)] });
            ShowStyle();
        }
    }

    internal void MoveSort(int index, int by)
    {
        if (Chosen is not { } style || index + by < 0 || index + by >= style.Sort.Length)
        {
            return;
        }
        SortKey[] keys = [.. style.Sort];
        (keys[index], keys[index + by]) = (keys[index + by], keys[index]);
        TryChange(style, style with { Sort = keys });
        ShowStyle();
        sortGrid.SelectedRow = index + by;
    }

    /// <summary>A cell of the sort list was changed.</summary>
    private void SortChanged()
    {
        if (IsLoading || Chosen is not { } style)
        {
            return;
        }
        string[] titles = [.. style.Columns.Select(c => c.Title)];
        SortKey[] keys = [.. sortRows.Select(r => new SortKey(Math.Max(Array.IndexOf(titles, r.Column), 0), r.Direction == SortRow.Down))];
        if (!TryChange(style, style with { Sort = keys }))
        {
            Application.Instance.AsyncInvoke(ShowStyle);
        }
    }

    private void WithSort(Action<int> action)
    {
        if (sortGrid.SelectedRow >= 0)
        {
            action(sortGrid.SelectedRow);
        }
    }

    /// <summary>Tick or untick a column for sharing, as a click on its box does.</summary>
    internal void Share(string title, bool isOn)
    {
        string[] keys = [.. sharing.SelectedKeys.Where(k => k != title)];
        sharing.SelectedKeys = isOn ? keys.Append(title) : keys;
    }

    private void ShareChanged()
    {
        if (Chosen is not { } style)
        {
            return;
        }
        string[] titles = [.. style.Columns.Select(c => c.Title)];
        int[] group = [.. sharing.SelectedKeys.Select(k => Array.IndexOf(titles, k)).Where(i => i >= 0).Order()];
        TableColumn[] columns = style.Columns;
        if (group.Length > 0 && style.Group.Length == 0 && !columns.Any(c => c.Value == "quantity"))
        {
            // Without a quantity column rows cannot be shared. The user decides whether one is added; no leaves nothing ticked.
            if (!AskForQuantity())
            {
                ShowStyle();
                return;
            }
            columns = [.. columns, new TableColumn("Quantity", "quantity", [], false, false, "none", "")];
        }
        TryChange(style, style with { Columns = columns, Group = group });
        ShowStyle();
    }
}
