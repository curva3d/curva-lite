using System.Text.Json.Nodes;
using CurvaLite.Drawings;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>Something in the model that Curva Lite made.</summary>
/// <param name="Id">Its id in Rhino.</param>
/// <param name="Name">What it is, for the user.</param>
/// <param name="Kind">The kind of its styles, or null when it has none.</param>
/// <param name="Style">The name of its style.</param>
internal sealed record Ours(Guid Id, string Name, ObjectKind? Kind, string? Style)
{
    /// <summary>The title of the page in Rhino's Properties panel with its settings.</summary>
    public string Page { get; private init; } = Name;

    /// <summary>What an object is, or null when it is not of Curva Lite.</summary>
    public static Ours? Of(DocumentModel model, RhinoObject item)
    {
        if (model.Get(item.Id) is { } known)
        {
            ObjectKind? kind = StyleStore.Kinds.Contains(known.Kind) ? known.Kind : null;
            string? named = known.Kind == ObjectKind.Section
                ? JsonNode.Parse(known.Record.Text)?["style"]?["name"]?.GetValue<string>()
                : known.Record.Settings()["style"]?.GetValue<string>();
            return new(item.Id, known.Kind.Words(), kind, named);
        }
        if (PlacedTable.Of(item) is { } table)
        {
            return new(item.Id, "Table", ObjectKind.Table, model.Tables.All.FirstOrDefault(t => t.Id == table.Table)?.Settings.Style);
        }
        if (PlacedDrawing.Of(item) is not { } drawing)
        {
            return null;
        }
        // Only opening elevations have styles so far. Their file may name a style that is gone: the first one stands in.
        return drawing.Record.IsElevation
            ? new(item.Id, "Opening elevation", ObjectKind.OpeningElevation, drawing.Record.Settings()["style"]?.GetValue<string>() is { Length: > 0 } style ? style : "Standard")
            : new(item.Id, "Drawing", null, null) { Page = drawing.Record.Kind == "section" ? "Section drawing" : "Plan drawing" };
    }
}
