using CurvaLite.Selection;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Selects all walls, or with an option the walls that join the picked ones, or the doors and windows in them.</summary>
[System.Runtime.InteropServices.Guid("0e3f701b-7029-4407-b1f0-eef05ffc3320")]
public sealed class SelWallsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SelWalls";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => WallSelection.Run(doc, mode));
}
