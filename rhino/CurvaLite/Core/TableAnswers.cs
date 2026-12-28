using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>A column of a table style.</summary>
/// <param name="Title">What its header says.</param>
/// <param name="Value">The name of the value it shows, as in the text of a tag, or <c>quantity</c>.</param>
/// <param name="ByKind">Another value for some kinds of objects, by kind.</param>
/// <param name="Unit">Whether numbers show their unit.</param>
/// <param name="Comma">Whether numbers have a decimal comma.</param>
/// <param name="Total">What the last row shows: <c>none</c>, <c>sum</c>, <c>average</c> or <c>count</c>.</param>
/// <param name="TotalText">A text around the total, such as <c>Total: %&lt;sum&gt;%</c>.</param>
/// <param name="TotalBorder">Whether the cell with the total has a heavier border.</param>
internal sealed record TableColumn(
    string Title, string Value, Dictionary<string, string> ByKind, bool Unit, bool Comma, string Total, string TotalText, bool TotalBorder = false);

/// <summary>A column to sort by, from 0.</summary>
internal sealed record SortKey(int Column, bool Descending);

/// <summary>A table style: which objects a table lists and how.</summary>
/// <param name="TextHeight">The height of its letters on paper, in millimetres.</param>
/// <param name="LineColour">The colour of its lines, as <c>#rrggbb</c>.</param>
internal sealed record TableStyle(
    string Name, string[] Kinds, TableColumn[] Columns, SortKey[] Sort, int[] Group, double TextHeight, string LineColour, string? Font = null, string? AnnotationStyle = null, bool ShowTotal = true) : IStyle
{
    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };
}

/// <summary>The table styles of a file, as they are saved in it.</summary>
internal sealed record TableStyleList(int Version, TableStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>The settings of a table. Objects on the levels or layers or with the styles named here are left out.</summary>
/// <param name="Dynamic">Whether it lists every object of the kinds of its style, also those made later. Otherwise only <paramref name="Objects"/>.</param>
internal sealed record TableSettings(
    string Name, string Style, bool Dynamic, Guid[] Levels, string[] Styles, string[] Layers, Guid[] Objects, string Description = "")
{
    /// <summary>Whether a filter leaves out objects.</summary>
    public bool IsFiltered => Levels.Length + Styles.Length + Layers.Length > 0;
}

/// <summary>A table as it is saved.</summary>
internal sealed record Table(int Version, Guid Id, TableSettings Settings);

/// <summary>The tables of a file, as they are saved in it.</summary>
internal sealed record TableList(int Version, Table[] Tables);

/// <summary>A row as the user sees it.</summary>
/// <param name="Ids">Its objects.</param>
/// <param name="Cells">Its values.</param>
/// <param name="Keys">For each value, the setting of all its objects that can be typed there, or null.</param>
internal sealed record ShownRow(Guid[] Ids, string[] Cells, string?[] Keys);

/// <summary>What a table shows.</summary>
/// <param name="Total">The last row, when a column has a total.</param>
/// <param name="TextHeight">The height of the letters on paper, in millimetres.</param>
internal sealed record TableContent(string Name, string[] Titles, ShownRow[] Rows, string[]? Total, double TextHeight, string LineColour)
{
    /// <summary>For each column, whether the cell with its total has a heavier border. Null when no column has one.</summary>
    public bool[]? TotalBorders { get; init; }

    /// <summary>The font of the letters, or null for Arial.</summary>
    public string? Font { get; init; }

    /// <summary>The Rhino annotation style whose font and text height the table takes, or null.</summary>
    public string? AnnotationStyle { get; init; }

    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>The edits of tables.</summary>
internal static class TableEdits
{
    public static JsonObject Add(Guid id, JsonObject settings) => Edits.Make("add_table", id, ("settings", settings.DeepClone()));

    /// <summary>Change one setting of tables.</summary>
    public static JsonObject Change(IEnumerable<Guid> ids, string setting, JsonNode? value) => new()
    {
        ["do"] = "change_tables",
        ["ids"] = Edits.Ids(ids),
        ["settings"] = new JsonObject { [setting] = value?.DeepClone() },
    };

    public static JsonObject Delete(IEnumerable<Guid> ids) => new() { ["do"] = "delete_tables", ["ids"] = Edits.Ids(ids) };

    /// <summary>
    /// What the core needs to know besides the model: the levels and the layers, only when a filter needs them, and another
    /// order than that of the style.
    /// </summary>
    public static JsonObject View(Rhino.RhinoDoc doc, TableSettings settings, SortKey? sort)
    {
        JsonObject view = [];
        if (settings.Levels.Length > 0 && LevelStore.Find(doc) is { } levels)
        {
            view["levels"] = Edits.Json(levels.List);
        }
        if (settings.Layers.Length > 0 && Models.Find(doc) is { } model)
        {
            JsonObject layers = [];
            foreach (Guid id in model.Objects.Keys)
            {
                if (model.Block(id) is { } block && doc.Layers.FindIndex(block.Attributes.LayerIndex) is { } layer)
                {
                    layers[id.ToString()] = layer.FullPath;
                }
            }
            view["layers"] = layers;
        }
        if (sort is not null)
        {
            view["sort"] = Edits.Json(sort);
        }
        if (StyleStore.AllOf(doc, ObjectKind.Table).OfType<TableStyle>().FirstOrDefault(s => s.Name == settings.Style) is { } style && PlainObjects.ListedBy(style))
        {
            view["plain"] = PlainObjects.Read(doc);
        }
        return view;
    }
}
