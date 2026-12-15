using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>
/// The tables of a document. They have no shape, so they are saved as a text of the document, like the styles: undo
/// covers them, and a document without that text has none.
/// </summary>
internal sealed class TableStore(RhinoDoc doc)
{
    private readonly DocumentText text = new(doc, "Tables");
    private string? saved = new DocumentText(doc, "Tables").Value;

    /// <summary>How the core names this list.</summary>
    public const string Name = "tables";

    /// <summary>The tables that the core has, in the order that the user sees.</summary>
    public IReadOnlyList<Table> All { get; private set; } = [];

    /// <summary>Whether Rhino changed the text: by undo, or by taking it over from an imported file.</summary>
    public bool IsTouched => text.Value != saved;

    public Table? Find(Guid id) => All.FirstOrDefault(t => t.Id == id);

    /// <summary>What a table shows now.</summary>
    /// <exception cref="CoreException">The table is gone.</exception>
    public TableContent Content(CoreSession core, Guid id, SortKey? sort = null) =>
        core.Table(id, TableEdits.View(doc, Find(id)?.Settings ?? throw new CoreException("The table is not in the model."), sort));

    /// <summary>The text in the document as the core reads it: no tables when it has none or it is damaged.</summary>
    public JsonNode Read()
    {
        saved = text.Value;
        try
        {
            if (saved is not null && JsonNode.Parse(saved) is JsonObject { } list && list["tables"] is JsonArray)
            {
                return list;
            }
        }
        catch (JsonException)
        {
            // Damaged data: the tables are gone, but the model is not.
        }
        return new JsonObject { ["version"] = 1, ["tables"] = new JsonArray() };
    }

    /// <summary>Remember what the core says.</summary>
    public void Track(TableList? tables) => All = tables?.Tables ?? All;

    /// <summary>Save changed tables in the document. Without any, nothing changed.</summary>
    public void Write(TableList? tables)
    {
        if (tables is null)
        {
            return;
        }
        text.Write(JsonSerializer.Serialize(tables, CoreSession.Names));
        saved = text.Value;
        Track(tables);
    }

    /// <summary>Take back what an import did to the text: the tables of another file are not ours.</summary>
    public void PutBack() => text.WriteUnrecorded(saved);
}
