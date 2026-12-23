using System.Collections.ObjectModel;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the wall styles or the slab styles, which have layers.</summary>
internal sealed class StylesDialog : StylesWindow
{
    private readonly RhinoDoc doc;
    private readonly GridView grid = new() { Size = new Size(360, 200), AllowMultipleSelection = false };
    private readonly Label total = new();
    private readonly TextBox height = new();
    private readonly TableLayout styleInputs = new() { Spacing = new Size(8, 4) };
    private readonly ObservableCollection<LayerRow> rows = [];

    public StylesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        this.doc = doc;
        MakeGrid();
        Fill(
            new Label
            {
                Text = draft.Kind == ObjectKind.Roof ? "The first layer is at the top of the roof. Layers are measured square to the slopes."
                    : draft.Kind == ObjectKind.Slab ? "The first layer is at the top of the slab."
                    : "The first layer is on the right of a wall, seen from its start to its end.",
            },
            End("Inside"),
            new TableRow(grid) { ScaleHeight = true },
            End("Outside"),
            ButtonRow.Of(
                ButtonRow.Button("Add", () => AddLayer(grid.SelectedRow)), ButtonRow.Button("Remove", () => WithRow(RemoveLayer)),
                ButtonRow.Button("Up", () => WithRow(i => MoveLayer(i, -1))), ButtonRow.Button("Down", () => WithRow(i => MoveLayer(i, 1)))),
            new TableRow(new TableLayout(new TableRow(new Label { Text = "Height", Visible = HasHeight(draft.Kind) }, height)) { Spacing = new Size(6, 0) }),
            total,
            styleInputs);
        height.Visible = HasHeight(draft.Kind);
        height.LostFocus += (_, _) => TypeHeight(height.Text);
        height.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter)
            {
                TypeHeight(height.Text);
            }
        };
    }

    /// <summary>Type the height of the walls of the style. Anything that is not a length is refused with the reason.</summary>
    /// <summary>Only the styles of walls have a height. Slabs and roofs are as high as their layers are thick.</summary>
    private static bool HasHeight(ObjectKind kind) => kind == ObjectKind.Wall;

    internal void TypeHeight(string text)
    {
        if (Chosen is { Height: not null } style && SettingField.ReadLength(text, doc, out double metres) && Math.Abs(metres - style.Height.Value) > 1e-9)
        {
            TryChange(style, style with { Height = metres });
        }
        else if (Chosen is { Height: not null } && !SettingField.ReadLength(text, doc, out _))
        {
            ShowStyle();
        }
    }

    /// <summary>What lies at an end of the list. A slab says it in the line above, and an empty row takes no room.</summary>
    private TableRow End(string name) => new(new Label { Text = name, Visible = Draft.Kind != ObjectKind.Slab });

    /// <summary>The rows of the style that is shown, for tests.</summary>
    internal IReadOnlyList<LayerRow> Rows => rows;

    /// <summary>The style that is shown.</summary>
    internal LayerStyle? Chosen => (LayerStyle?)Current;

    /// <summary>Put a layer after the selected one, or last.</summary>
    internal void AddLayer(int after)
    {
        int at = after < 0 ? rows.Count : after + 1;
        Arrange(all => all.Insert(at, new StyleLayer("Layer", 0.01, "finish")), at);
    }

    internal void RemoveLayer(int index) => Arrange(all => all.RemoveAt(index), Math.Min(index, rows.Count - 2));

    /// <summary>Move a layer towards the first (-1) or the last (1) one.</summary>
    internal void MoveLayer(int index, int by)
    {
        if (index + by >= 0 && index + by < rows.Count)
        {
            Arrange(all => (all[index], all[index + by]) = (all[index + by], all[index]), index + by);
        }
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        rows.Clear();
        foreach (StyleLayer layer in Chosen?.Layers ?? [])
        {
            rows.Add(new LayerRow(layer, doc, LayersChanged));
        }
        ShowTotal();
    }

    /// <summary>The inputs that a Grasshopper style sets for all its objects, with what their controls show, for tests.</summary>
    internal Dictionary<string, Control> StyleInputs { get; } = [];

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        styleInputs.Rows.Clear();
        StyleInputs.Clear();
        styleInputs.Visible = Chosen?.Grasshopper is not null;
        if (Chosen?.Grasshopper is not { } gh)
        {
            return;
        }
        // The layers stay: their thickness is that of the wall, which the definition is told and doors are placed in.
        Gh.GhStyleDialogs.ShowInputs(styleInputs, StyleInputs, gh, (input, value) =>
        {
            if (!IsLoading && Chosen is { Grasshopper: { } now } current)
            {
                TryChange(current, current with { Grasshopper = now with { Inputs = [.. now.Inputs.Select(i => i.Name == input.Name ? i with { Value = value } : i)] } });
            }
        });
        Say($"Made from the Grasshopper file {gh.FileName}. Press Edit to change its other parameters.");
    }

    private void Arrange(Action<List<StyleLayer>> change, int selected)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        List<StyleLayer> layers = [.. style.Layers];
        change(layers);
        bool done = TryChange(style, style with { Layers = [.. layers] });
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
        if (TryChange(style, style with { Layers = [.. rows.Select(r => r.Layer)] }))
        {
            ShowTotal();
        }
        else
        {
            // The grid is still busy with the cell.
            Application.Instance.AsyncInvoke(ShowStyle);
        }
    }

    private void ShowTotal()
    {
        height.Text = Chosen?.Height is { } metres ? SettingField.ShowExactly(metres, doc) : "";
        total.Text = $"Thickness: {SettingField.ShowExactly(Chosen?.Thickness ?? 0, doc)}";
    }

    private void MakeGrid()
    {
        grid.DataStore = rows;
        GridColumn Column(string title, Cell cell, int width) =>
            new() { HeaderText = title, DataCell = cell, Editable = true, Width = width, Sortable = false };
        grid.Columns.Add(Column("Layer", new TextBoxCell { Binding = Binding.Property((LayerRow r) => r.Name) }, 150));
        grid.Columns.Add(Column("Thickness", new TextBoxCell { Binding = Binding.Property((LayerRow r) => r.Thickness) }, 100));
        grid.Columns.Add(Column(
            "Kind", new ComboBoxCell { DataStore = LayerRow.Kinds, Binding = Binding.Property((LayerRow r) => r.Kind) }, 90));
        grid.Columns.Add(Column(
            "Wraps", new ComboBoxCell { DataStore = LayerRow.Wraps, Binding = Binding.Property((LayerRow r) => r.Wrap) }, 90));
        grid.Columns.Add(Column(
            "Function", new ComboBoxCell { DataStore = LayerRow.Functions, Binding = Binding.Property((LayerRow r) => r.Function) }, 100));
    }

    private void WithRow(Action<int> action)
    {
        if (grid.SelectedRow >= 0)
        {
            action(grid.SelectedRow);
        }
    }
}
