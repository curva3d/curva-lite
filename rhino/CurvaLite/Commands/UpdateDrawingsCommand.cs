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
        Updating.Drawings(doc, [.. doc.Objects.GetSelectedObjects(false, false)]));
}
