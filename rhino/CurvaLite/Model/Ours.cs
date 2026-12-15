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
    /// <summary>What an object is, or null when it is not of Curva Lite.</summary>
    public static Ours? Of(DocumentModel model, RhinoObject item)
    {
        if (model.Get(item.Id) is { } known)
        {
            ObjectKind? kind = StyleStore.Kinds.Contains(known.Kind) ? known.Kind : null;
            return new(item.Id, known.Kind.Words(), kind, known.Record.Settings()["style"]?.GetValue<string>());
        }
        if (PlacedTable.Of(item) is { } table)
        {
            return new(item.Id, "Table", ObjectKind.Table, model.Tables.All.FirstOrDefault(t => t.Id == table.Table)?.Settings.Style);
        }
        return PlacedDrawing.Of(item) is null ? null : new(item.Id, "Drawing", null, null);
    }
}
