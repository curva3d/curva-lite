using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Makes the selected tables in the model and on layouts again from the model as it is now, or all when none is selected.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a54")]
public sealed class UpdateTablesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "UpdateTables";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        PlacedTable[] wanted = [.. doc.Objects.GetSelectedObjects(false, false).Select(PlacedTable.Of).OfType<PlacedTable>()];
        wanted = wanted.Length > 0 ? wanted : PlacedTable.All(doc);
        if (wanted.Length == 0)
        {
            RhinoApp.WriteLine("There is no table in the model or on a layout.");
            return Result.Nothing;
        }
        DocumentModel model = Models.For(doc);
        int updated = 0;
        foreach (PlacedTable placed in wanted)
        {
            if (model.Tables.Find(placed.Table) is null)
            {
                // The table was removed in the panel. What it showed stays, as a drawing does without its level.
                RhinoApp.WriteLine("A table was removed from the panel, so it cannot be updated.");
                continue;
            }
            TableBlocks.Replace(doc, placed, model.Tables.Content(model.Core, placed.Table));
            updated++;
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine(updated == 1 ? "1 table updated." : $"{updated} tables updated.");
        return updated > 0 ? Result.Success : Result.Failure;
    });
}
