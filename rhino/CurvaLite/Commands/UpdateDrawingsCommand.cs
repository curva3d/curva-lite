using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Makes the selected drawings again from the model as it is now, or all when none is selected.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0b")]
public sealed class UpdateDrawingsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "UpdateDrawings";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        PlacedDrawing[] wanted = [.. doc.Objects.GetSelectedObjects(false, false).Select(PlacedDrawing.Of).OfType<PlacedDrawing>()];
        wanted = wanted.Length > 0 ? wanted : DrawingMaker.All(doc);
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
        if (DrawingMaker.Make(doc, [.. possible.Select(d => ((PlacedDrawing?)d, (JsonObject?)null))]) is not { } made)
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
    });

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
