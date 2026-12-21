using System.Collections.ObjectModel;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>
/// The value tab of the selected column: lines of a type of object, a style or all styles, and the value it shows.
/// The lines are kept in the lines of <c>ByKind</c> of the column: <c>door</c> for a type, <c>door/Style</c> for one style.
/// </summary>
internal sealed partial class TablesDialog
{
    /// <summary>What the style cell says for a line that holds for every style.</summary>
    public const string AllStyles = "All styles";

    /// <summary>A line of the value tab.</summary>
    internal sealed class ValueLine(Action changed)
    {
        private string kind = "", style = AllStyles, value = "";

        public string Kind
        {
            get => kind;
            set
            {
                kind = value;
                changed();
            }
        }

        public string Style
        {
            get => style;
            set
            {
                style = value;
                changed();
            }
        }

        /// <summary>The value by its plain name, such as <c>Width</c>.</summary>
        public string Value
        {
            get => value;
            set
            {
                this.value = value;
                changed();
            }
        }

        public object KindCell
        {
            get => Kind;
            set => Kind = value as string ?? Kind;
        }

        public object StyleCell
        {
            get => Style;
            set => Style = value as string ?? Style;
        }

        public object ValueCell
        {
            get => Value;
            set => Value = value as string ?? Value;
        }

        /// <summary>Set without telling anyone.</summary>
        public void Load(string kind, string style, string value) => (this.kind, this.style, this.value) = (kind, style, value);
    }

    private readonly GridView valueGrid = new() { Size = new Size(420, 90), AllowMultipleSelection = false };
    private readonly ObservableCollection<ValueLine> valueRows = [];
    private readonly ComboBoxCell valueKinds = new();
    private readonly ComboBoxCell valueStyles = new();

    /// <summary>The lines of the value tab of the selected column, for tests.</summary>
    internal IReadOnlyList<ValueLine> ValueLines => valueRows;

    /// <summary>Select a column of the grid, for tests.</summary>
    /// <summary>The lines of the selected column as the style has them, for tests.</summary>
    internal Dictionary<string, string> SelectedByKind => SelectedColumn?.ByKind ?? [];

    internal void SelectColumn(int index) => grid.SelectedRow = index;

    private Control MakeValueTab()
    {
        valueGrid.DataStore = valueRows;
        valueKinds.Binding = Binding.Property((ValueLine l) => l.KindCell);
        valueStyles.Binding = Binding.Property((ValueLine l) => l.StyleCell);
        valueGrid.Columns.Add(new GridColumn { HeaderText = "Type of object", DataCell = valueKinds, Editable = true, Width = 120, Sortable = false });
        valueGrid.Columns.Add(new GridColumn { HeaderText = "Style", DataCell = valueStyles, Editable = true, Width = 140, Sortable = false });
        valueGrid.Columns.Add(new GridColumn
        {
            HeaderText = "Value",
            DataCell = new ComboBoxCell
            {
                DataStore = ValueCodes.With(Draft.Doc, ValueCodes.OfObjects).Select(c => c.Name).ToArray(),
                Binding = Binding.Property((ValueLine l) => l.ValueCell),
            },
            Editable = true,
            Width = 140,
            Sortable = false,
        });
        grid.SelectionChanged += (_, _) => ShowValueLines();
        return new TableLayout(
            new Label { Text = "Value of the selected column, by type of object and style. A line for one style wins over All styles." },
            new TableRow(valueGrid) { ScaleHeight = true },
            ButtonRow.Of(ButtonRow.Button("Add", AddValueLine), ButtonRow.Button("Remove", () => WithValueLine(RemoveValueLine))))
        { Spacing = new Size(6, 4) };
    }

    private static ObjectKind? KindOf(string key) => Enum.GetValues<ObjectKind>().Cast<ObjectKind?>().FirstOrDefault(k => k!.Value.Key() == key);

    private string[] StylesOf(string kind) => KindOf(kind) is { } k ? [AllStyles, .. StyleStore.AllOf(Draft.Doc, k).Select(s => s.Name)] : [AllStyles];

    private TableColumn? SelectedColumn => Chosen is { } s && grid.SelectedRow >= 0 && grid.SelectedRow < s.Columns.Length ? s.Columns[grid.SelectedRow] : null;

    private void ShowValueLines()
    {
        valueRows.Clear();
        if (Chosen is not { } style || SelectedColumn is not { } column)
        {
            return;
        }
        valueKinds.DataStore = style.Kinds;
        valueStyles.DataStore = style.Kinds.SelectMany(StylesOf).Distinct().ToArray();
        // A type that is not ticked leaves the lines, and they come back with a tick.
        foreach ((string key, string code) in column.ByKind.Where(p => style.Kinds.Contains(p.Key.Split('/', 2)[0])).OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string[] parts = key.Split('/', 2);
            ValueLine line = new(ValueLineChanged);
            line.Load(parts[0], parts.Length > 1 ? parts[1] : AllStyles, ValueCodes.NameOf(code));
            valueRows.Add(line);
        }
    }

    /// <summary>Add a line for a type that has none yet, with what the column shows for all.</summary>
    internal void AddValueLine()
    {
        if (Chosen is not { } style || SelectedColumn is not { } column)
        {
            return;
        }
        string[] used = [.. column.ByKind.Keys.Where(k => !k.Contains('/'))];
        string? kind = style.Kinds.FirstOrDefault(k => !used.Contains(k));
        if (kind is null)
        {
            Say("Every type of this style has a line. Choose a style in a line to add one for it.");
            return;
        }
        SetLines(valueRows.Select(l => (l.Kind, l.Style, l.Value)).Append((kind, AllStyles, ValueCodes.NameOf(column.Value))));
        valueGrid.SelectedRow = valueRows.Count - 1;
    }

    internal void RemoveValueLine(int index) =>
        SetLines(valueRows.Where((_, i) => i != index).Select(l => (l.Kind, l.Style, l.Value)));

    private void WithValueLine(Action<int> action)
    {
        if (valueGrid.SelectedRow >= 0)
        {
            action(valueGrid.SelectedRow);
        }
    }

    private void ValueLineChanged()
    {
        if (!IsLoading)
        {
            SetLines(valueRows.Select(l => (l.Kind, l.Style, l.Value)), rebuild: false);
        }
    }

    /// <summary>Make the lines those of the column. The lines of types that are not ticked stay as they are.</summary>
    private void SetLines(IEnumerable<(string Kind, string Style, string Value)> lines, bool rebuild = true)
    {
        if (Chosen is not { } style || SelectedColumn is not { } column)
        {
            return;
        }
        int selected = grid.SelectedRow;
        Dictionary<string, string> byKind = column.ByKind.Where(p => !style.Kinds.Contains(p.Key.Split('/', 2)[0])).ToDictionary(p => p.Key, p => p.Value);
        foreach ((string kind, string styleName, string value) in lines)
        {
            byKind[styleName is AllStyles or "" ? kind : $"{kind}/{styleName}"] = ValueCodes.CodeOf(value);
        }
        if (rebuild)
        {
            Arrange(all => all[selected] = all[selected] with { ByKind = byKind }, selected);
            ShowValueLines();
            return;
        }
        // A cell is being edited: the grid keeps its lines, and only a refusal shows the style again.
        TableColumn[] columns = [.. style.Columns];
        columns[selected] = column with { ByKind = byKind };
        if (!TryChange(style, style with { Columns = columns }))
        {
            Application.Instance.AsyncInvoke(ShowStyle);
        }
    }
}
