using System.Collections.ObjectModel;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the wall styles. It answers whether the user wants to keep the changes.</summary>
internal sealed class WallStylesDialog : Dialog<bool>
{
    private readonly RhinoDoc doc;
    private readonly StyleDraft draft;
    private readonly ListBox list = new() { Size = new Size(200, 260) };
    private readonly TextBox name = new();
    private readonly GridView grid = new() { Size = new Size(360, 200), AllowMultipleSelection = false };
    private readonly Label total = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 48 };
    private readonly ObservableCollection<LayerRow> rows = [];
    private bool isLoading;

    public WallStylesDialog(RhinoDoc doc, StyleDraft draft)
    {
        (this.doc, this.draft) = (doc, draft);
        Title = "Wall styles";
        Padding = new Padding(12);
        Resizable = true;
        list.SelectedIndexChanged += (_, _) => ShowStyle();
        name.LostFocus += (_, _) => Rename();
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter)
            {
                Rename();
                e.Handled = true;
            }
        };
        MakeGrid();
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(true);
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(false);
        Content = new TableLayout(
            new TableRow(new TableCell(StylePart()), new TableCell(LayerPart(), true)) { ScaleHeight = true },
            new TableRow(new TableCell(), new TableCell(Buttons(null, ok, AbortButton))))
        { Spacing = new Size(12, 8) };
        ShowList(0);
    }

    /// <summary>The rows of the style that is shown, for tests.</summary>
    internal IReadOnlyList<LayerRow> Rows => rows;

    /// <summary>The style that is shown.</summary>
    internal WallStyle? Chosen => list.SelectedIndex >= 0 && list.SelectedIndex < draft.Styles.Count ? draft.Styles[list.SelectedIndex] : null;

    internal void New() => Add(draft.Styles[0] with { Name = draft.FreeName("New style") });

    internal void Duplicate()
    {
        if (Chosen is { } style)
        {
            Add(style with { Name = draft.FreeName($"{style.Name} copy") });
        }
    }

    internal void Delete()
    {
        if (Chosen is { } style)
        {
            int index = list.SelectedIndex;
            Try(Edits.DeleteStyle(style.Name));
            ShowList(Math.Min(index, draft.Styles.Count - 1));
        }
    }

    /// <summary>Give the style the name that was typed.</summary>
    internal void Rename()
    {
        if (!isLoading && Chosen is { } style && name.Text.Trim() != style.Name)
        {
            Try(Edits.ChangeStyle(style.Name, style with { Name = name.Text }));
            ShowList(list.SelectedIndex);
        }
    }

    internal void Select(string style, string? newName = null)
    {
        list.SelectedIndex = draft.Styles.ToList().FindIndex(s => s.Name == style);
        name.Text = newName ?? style;
    }

    /// <summary>Put a layer after the selected one, or last.</summary>
    internal void AddLayer(int after)
    {
        int at = after < 0 ? rows.Count : after + 1;
        Arrange(all => all.Insert(at, new StyleLayer("Layer", 0.01, "finish")), at);
    }

    internal void RemoveLayer(int index) => Arrange(all => all.RemoveAt(index), Math.Min(index, rows.Count - 2));

    /// <summary>Move a layer towards the left (-1) or the right (1) of the wall.</summary>
    internal void MoveLayer(int index, int by)
    {
        if (index + by >= 0 && index + by < rows.Count)
        {
            Arrange(all => (all[index], all[index + by]) = (all[index + by], all[index]), index + by);
        }
    }

    private void Add(WallStyle style)
    {
        Try(Edits.AddStyle(style));
        ShowList(draft.Styles.Count - 1);
    }

    private void Arrange(Action<List<StyleLayer>> change, int selected)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        List<StyleLayer> layers = [.. style.Layers];
        change(layers);
        bool done = Try(Edits.ChangeStyle(style.Name, style with { Layers = [.. layers] }));
        ShowStyle();
        if (done && selected >= 0)
        {
            grid.SelectedRow = selected;
        }
    }

    /// <summary>A cell was changed.</summary>
    private void LayersChanged()
    {
        if (Chosen is not { } style)
        {
            return;
        }
        if (Try(Edits.ChangeStyle(style.Name, style with { Layers = [.. rows.Select(r => r.Layer)] })))
        {
            ShowTotal();
        }
        else
        {
            // The grid is still busy with the cell.
            Application.Instance.AsyncInvoke(ShowStyle);
        }
    }

    private bool Try(System.Text.Json.Nodes.JsonObject edit)
    {
        bool done = draft.Try(edit);
        message.Text = draft.Error ?? "";
        return done;
    }

    private void ShowList(int selected)
    {
        isLoading = true;
        list.Items.Clear();
        list.Items.AddRange(draft.Styles.Select(s => new ListItem { Text = s.Name }));
        list.SelectedIndex = selected;
        isLoading = false;
        ShowStyle();
    }

    private void ShowStyle()
    {
        if (isLoading)
        {
            return;
        }
        name.Text = Chosen?.Name ?? "";
        rows.Clear();
        foreach (StyleLayer layer in Chosen?.Layers ?? [])
        {
            rows.Add(new LayerRow(layer, doc, LayersChanged));
        }
        ShowTotal();
    }

    private void ShowTotal() =>
        total.Text = $"Thickness: {LayerRow.ShowThickness(Chosen?.Thickness ?? 0, doc)}";

    private void MakeGrid()
    {
        grid.DataStore = rows;
        GridColumn Column(string title, Cell cell, int width) =>
            new() { HeaderText = title, DataCell = cell, Editable = true, Width = width, Sortable = false };
        grid.Columns.Add(Column("Layer", new TextBoxCell { Binding = Binding.Property((LayerRow r) => r.Name) }, 150));
        grid.Columns.Add(Column("Thickness", new TextBoxCell { Binding = Binding.Property((LayerRow r) => r.Thickness) }, 100));
        grid.Columns.Add(Column(
            "Kind", new ComboBoxCell { DataStore = LayerRow.Kinds, Binding = Binding.Property((LayerRow r) => r.Kind) }, 90));
    }

    private TableLayout StylePart() => new(
        new TableRow(list) { ScaleHeight = true },
        Buttons(Make("New", New), Make("Duplicate", Duplicate), Make("Delete", Delete)))
    { Spacing = new Size(6, 6) };

    private TableLayout LayerPart() => new(
        new TableLayout(new TableRow(
            new Label { Text = "Name", VerticalAlignment = VerticalAlignment.Center }, new TableCell(name, true)))
        { Spacing = new Size(6, 0) },
        new Label { Text = "The first layer is on the left of a wall, seen from its start to its end." },
        new TableRow(grid) { ScaleHeight = true },
        Buttons(
            Make("Add", () => AddLayer(grid.SelectedRow)), Make("Remove", () => WithRow(RemoveLayer)),
            Make("Up", () => WithRow(i => MoveLayer(i, -1))), Make("Down", () => WithRow(i => MoveLayer(i, 1)))),
        total,
        message)
    { Spacing = new Size(6, 6) };

    private void WithRow(Action<int> action)
    {
        if (grid.SelectedRow >= 0)
        {
            action(grid.SelectedRow);
        }
    }

    private static Button Make(string text, Action action)
    {
        Button button = new() { Text = text };
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Buttons side by side. Null is empty space that takes what is left.</summary>
    private static TableLayout Buttons(params Button?[] buttons)
    {
        IEnumerable<TableCell> cells = buttons.Select(b => new TableCell(b, b is null));
        return new TableLayout(new TableRow(buttons.Contains(null) ? cells : cells.Append(new TableCell(null, true))))
        {
            Spacing = new Size(6, 0),
        };
    }
}