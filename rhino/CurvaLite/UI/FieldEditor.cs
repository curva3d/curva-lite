using System.Collections.ObjectModel;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>A line of the list of fields.</summary>
internal sealed class FieldItem(FieldRow row)
{
    public FieldRow Row { get; } = row;

    public string Name => Row.Line.Name;

    public string Category => Row.Line.Category;

    public string Kind { get; init; } = "";

    public string Value { get; set; } = row.Value;

    public string Objects => Row.Line.Objects.Length == 0 ? "All" : string.Join(", ", Row.Line.Objects);

    public string Layers => Row.Line.Layers.Length == 0 ? "All" : string.Join(", ", Row.Line.Layers);
}

/// <summary>
/// The list of fields of the file or of a style, with Add, Edit and Remove, a value for each field, and filters by kind of
/// object and by layer.
/// </summary>
internal sealed class FieldEditor : Panel
{
    private const string AllKinds = "All kinds", AllLayers = "All layers";

    private readonly IFieldSource source;
    private readonly ObservableCollection<FieldItem> items = [];
    private readonly GridView grid = new() { AllowMultipleSelection = false, Size = new Size(560, 200) };
    private readonly DropDown kindFilter = new(), layerFilter = new();
    private readonly Label message = new() { Wrap = WrapMode.Word };
    private bool isLoading;

    /// <param name="source">Where the fields are kept.</param>
    public FieldEditor(IFieldSource source)
    {
        this.source = source;
        Prompt = field => new FieldDialog(source, field).ShowModal(this);
        grid.DataStore = items;
        GridColumn Column(string title, string property, bool editable, int width) => new()
        {
            HeaderText = title,
            DataCell = new TextBoxCell { Binding = Binding.Delegate<FieldItem, string>(i => PropertyOf(i, property)) },
            Editable = editable,
            Width = width,
            Sortable = false,
        };
        grid.Columns.Add(Column("Name", nameof(FieldItem.Name), false, 130));
        grid.Columns.Add(Column("Category", nameof(FieldItem.Category), false, 80));
        grid.Columns.Add(Column("Type", nameof(FieldItem.Kind), false, 80));
        grid.Columns.Add(ValueColumn());
        grid.Columns.Add(Column("Objects", nameof(FieldItem.Objects), false, 100));
        grid.Columns.Add(Column("Layers", nameof(FieldItem.Layers), false, 100));
        grid.CellEdited += (_, e) =>
        {
            if (!isLoading && e.Item is FieldItem item)
            {
                Say(source.Type(item.Name, item.Value));
                Refresh();
            }
        };
        grid.CellDoubleClick += (_, _) => EditSelected();
        kindFilter.SelectedIndexChanged += (_, _) => Refresh();
        layerFilter.SelectedIndexChanged += (_, _) => Refresh();
        kindFilter.DataStore = new[] { AllKinds }.Concat(source.ObjectKinds).ToList();
        layerFilter.DataStore = new[] { AllLayers }.Concat(source.Layers).ToList();
        kindFilter.SelectedIndex = layerFilter.SelectedIndex = 0;
        Content = new TableLayout(
            new TableRow(ButtonRow.Of(kindFilter, layerFilter)),
            new TableRow(grid) { ScaleHeight = true },
            new TableRow(ButtonRow.Of(ButtonRow.Button("Add", Add), ButtonRow.Button("Edit", EditSelected), ButtonRow.Button("Remove", RemoveSelected))),
            new TableRow(message))
        { Spacing = new Size(6, 6) };
        Refresh();
    }

    /// <summary>Asks whether to go on, with a text. A test says yes.</summary>
    internal Func<string, bool> Ask { get; set; } = text =>
        MessageBox.Show(text, "Curva Lite", MessageBoxButtons.YesNo, MessageBoxType.Question) == DialogResult.Yes;

    /// <summary>Asks the user for a new field, or the changes to one. A test answers it.</summary>
    internal Func<FieldDefinition?, FieldDefinition?> Prompt { get; set; }

    /// <summary>The last thing said, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The lines now shown, for tests.</summary>
    internal IReadOnlyList<FieldItem> Items => items;

    /// <summary>Show only the fields that objects of a kind have, or all with an empty text.</summary>
    internal void FilterKind(string kind) => kindFilter.SelectedIndex = Math.Max(0, kindFilter.DataStore.Cast<string>().ToList().IndexOf(kind));

    /// <summary>Show only the fields that objects on a layer have, or all with an empty text.</summary>
    internal void FilterLayer(string layer) => layerFilter.SelectedIndex = Math.Max(0, layerFilter.DataStore.Cast<string>().ToList().IndexOf(layer));

    /// <summary>Make a field. Answers why not, or null.</summary>
    internal string? Add(FieldDefinition field)
    {
        string? why = source.Add(field);
        Say(why);
        Refresh();
        return why;
    }

    /// <summary>Change the field with this name.</summary>
    internal string? Change(string name, FieldDefinition field)
    {
        string? why = source.Edit(name, field);
        Say(why);
        Refresh();
        return why;
    }

    /// <summary>What the user is asked before a field goes: how many objects and styles lose a value.</summary>
    internal static string RemoveQuestion(string name, int objects, int styles)
    {
        List<string> lose = [];
        if (objects > 0)
        {
            lose.Add($"{objects} object{(objects == 1 ? "" : "s")}");
        }
        if (styles > 0)
        {
            lose.Add($"{styles} style{(styles == 1 ? "" : "s")}");
        }
        return lose.Count == 0
            ? $"Remove the field \"{name}\"?"
            : $"Remove the field \"{name}\"? {string.Join(" and ", lose)} {(objects + styles == 1 ? "has" : "have")} a value of it, and lose{(objects + styles == 1 ? "s" : "")} it.";
    }

    /// <summary>Remove the field with this name, after a question that says how many objects lose a value.</summary>
    internal string? Remove(string name)
    {
        string question = RemoveQuestion(name, source.Uses(name), source.StyleUses(name));
        if (!Ask(question))
        {
            return null;
        }
        string? why = source.Remove(name);
        Say(why);
        Refresh();
        return why;
    }

    /// <summary>Type the value of a field.</summary>
    internal string? Type(string name, string text)
    {
        string? why = source.Type(name, text);
        Say(why);
        Refresh();
        return why;
    }

    /// <summary>Choose a field by its name.</summary>
    internal void Select(string name) => grid.SelectedRow = items.ToList().FindIndex(i => i.Name == name);

    private static string PropertyOf(FieldItem item, string property) => property switch
    {
        nameof(FieldItem.Name) => item.Name,
        nameof(FieldItem.Category) => item.Category,
        nameof(FieldItem.Kind) => item.Kind,
        nameof(FieldItem.Objects) => item.Objects,
        nameof(FieldItem.Layers) => item.Layers,
        _ => item.Value,
    };

    private GridColumn ValueColumn() => new()
    {
        HeaderText = "Value",
        DataCell = new TextBoxCell { Binding = Binding.Property((FieldItem i) => i.Value) },
        Editable = true,
        Width = 120,
        Sortable = false,
    };

    private FieldItem? Selected => grid.SelectedRow >= 0 && grid.SelectedRow < items.Count ? items[grid.SelectedRow] : null;

    private void Add()
    {
        if (Prompt(null) is { } field)
        {
            Add(field);
        }
    }

    private void EditSelected()
    {
        if (Selected is { Row.IsHere: true } item && Prompt(item.Row.Line.Definition) is { } field)
        {
            Change(item.Name, field);
        }
        else if (Selected is { Row.IsHere: false })
        {
            Say("This field belongs to the file. Change it there.");
        }
    }

    private void RemoveSelected()
    {
        if (Selected is { Row.IsHere: true } item)
        {
            Remove(item.Name);
        }
        else if (Selected is { Row.IsHere: false })
        {
            Say("This field belongs to the file. Remove it there.");
        }
    }

    private void Say(string? text) => message.Text = text ?? "";

    /// <summary>Read the list again.</summary>
    internal void Refresh()
    {
        isLoading = true;
        string? kindName = kindFilter.SelectedIndex > 0 ? kindFilter.SelectedKey ?? kindFilter.DataStore.Cast<string>().ElementAt(kindFilter.SelectedIndex) : null;
        string? layerName = layerFilter.SelectedIndex > 0 ? layerFilter.DataStore.Cast<string>().ElementAt(layerFilter.SelectedIndex) : null;
        FieldKindInfo[] kinds = [.. source.Kinds];
        string Label(string kind) => kinds.FirstOrDefault(k => k.Kind == kind)?.Label ?? kind;
        items.Clear();
        foreach (FieldRow row in source.Rows())
        {
            FieldLine line = row.Line;
            bool kindFits = kindName is null || line.Objects.Length == 0 || line.Objects.Contains(kindName);
            bool layerFits = layerName is null || line.Layers.Length == 0 || line.Layers.Contains(layerName);
            if (kindFits && layerFits)
            {
                items.Add(new FieldItem(row) { Kind = Label(line.Kind) });
            }
        }
        isLoading = false;
    }
}
