using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace CurvaLite.Commands;

/// <summary>
/// What the update commands do. The commands for drawings, spaces and tables and the one `Update` share it, so that
/// `Update` is one undo step made of the same steps.
/// </summary>
internal static class Updating
{
    /// <summary>Brings every kind that needs it up to date, from the selection or from everything when nothing is selected.</summary>
    public static Result All(RhinoDoc doc, RhinoObject[] selected)
    {
        Result[] results = [Drawings(doc, selected), Spaces(doc, selected), Tables(doc, selected)];
        return results.Contains(Result.Success) ? Result.Success : results.Contains(Result.Failure) ? Result.Failure : Result.Nothing;
    }

    /// <summary>Makes the selected drawings again, or all when nothing is selected.</summary>
    public static Result Drawings(RhinoDoc doc, RhinoObject[] selected)
    {
        PlacedDrawing[] wanted = selected.Length == 0 ? DrawingMaker.All(doc) : [.. WithSectionLines(doc, selected)];
        if (wanted.Length == 0)
        {
            RhinoApp.WriteLine("There is no plan or section drawing in this model.");
            return Result.Nothing;
        }
        // One that lost its level or section line must not keep the others from being updated.
        PlacedDrawing[] possible = [.. wanted.Where(d => IsPossible(doc, d))];
        if (possible.Length == 0)
        {
            return Result.Failure;
        }
        RhinoApp.SetCommandPromptMessage("Making the drawings again. Press Esc to stop");
        if (DrawingMaker.Make(doc, [.. possible.Select(d => ((PlacedDrawing?)d, (System.Text.Json.Nodes.JsonObject?)null))]) is not { } made)
        {
            return Result.Cancel;
        }
        foreach ((PlacedDrawing old, MadeDrawing now) in possible.Zip(made))
        {
            DrawingMaker.Write(doc, old, now);
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine(made.Length == 1 ? "1 drawing updated." : $"{made.Length} drawings updated.");
        return Result.Success;
    }

    /// <summary>
    /// The selected drawings, and every drawing made from a selected section line. A drawing counts once, also when its line is
    /// selected too. A line without drawings says so.
    /// </summary>
    private static IEnumerable<PlacedDrawing> WithSectionLines(RhinoDoc doc, RhinoObject[] selected)
    {
        Guid[] lines = [.. selected.Select(o => o.Id).Where(id => Models.Find(doc)?.Objects.TryGetValue(id, out Tracked? found) == true && found.Kind == ObjectKind.Section)];
        PlacedDrawing[] all = lines.Length == 0 ? [] : DrawingMaker.All(doc);
        Guid? LineOf(PlacedDrawing d) => Guid.TryParse(d.Record.Settings()["section"]?.GetValue<string>(), out Guid line) ? line : null;
        foreach (Guid line in lines.Where(l => !all.Any(d => LineOf(d) == l)))
        {
            RhinoApp.WriteLine("No drawing is made from this section line, so nothing is updated.");
        }
        return selected.Select(PlacedDrawing.Of).OfType<PlacedDrawing>()
            .Concat(all.Where(d => LineOf(d) is { } line && lines.Contains(line)))
            .DistinctBy(d => d.Block.Id);
    }

    /// <summary>Fills the rooms of the selected spaces again, or those of all spaces when nothing is selected.</summary>
    public static Result Spaces(RhinoDoc doc, RhinoObject[] selected)
    {
        DocumentModel model = Models.For(doc);
        Guid[] all = [.. (Models.Find(doc)?.Objects.Values.Where(o => o.Kind == ObjectKind.Space).Select(o => o.Record.Id) ?? [])];
        HashSet<Guid> chosen = [.. selected.Select(o => o.Id)];
        Guid[] selectedSpaces = [.. all.Where(chosen.Contains)];
        Guid[] wanted = [.. all.Where(id => model.Get(id) is { } t && t.Record.FillsRoom())
            .Where(id => selected.Length == 0 || selectedSpaces.Contains(id))];
        if (wanted.Length == 0)
        {
            RhinoApp.WriteLine(selectedSpaces.Length > 0
                ? "The selected spaces have an outline of their own, so there is no room to fill."
                : "There is no space in this model that fills a room.");
            return Result.Nothing;
        }
        model.Edit(SpaceEdits.Update(wanted, SpatialElements.Around(doc)));
        doc.Views.Redraw();
        int open = wanted.Count(id => model.Get(id) is { Space.Rings.Length: 0 });
        RhinoApp.WriteLine(wanted.Length == 1 ? "1 space updated." : $"{wanted.Length} spaces updated.");
        if (open > 0)
        {
            RhinoApp.WriteLine(open == 1 ? "1 space is in a room that is not closed." : $"{open} spaces are in rooms that are not closed.");
        }
        return Result.Success;
    }

    /// <summary>Makes the selected tables again in the model and on layouts, or all when nothing is selected.</summary>
    public static Result Tables(RhinoDoc doc, RhinoObject[] selected)
    {
        PlacedTable[] wanted = selected.Length == 0 ? PlacedTable.All(doc)
            : [.. selected.Select(PlacedTable.Of).OfType<PlacedTable>()];
        if (wanted.Length == 0)
        {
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
    }

    private static bool IsPossible(RhinoDoc doc, PlacedDrawing drawing)
    {
        try
        {
            if (DrawingMaker.Lost(doc, drawing) is not { } lost)
            {
                return true;
            }
            RhinoApp.WriteLine(lost);
        }
        catch (CoreException e)
        {
            // A drawing of a newer version of Curva Lite.
            RhinoApp.WriteLine(e.Message);
        }
        return false;
    }
}
