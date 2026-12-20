using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Fills the rooms of the selected spaces again after walls changed, or those of all spaces when none is selected.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a32")]
public sealed class UpdateSpacesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "UpdateSpaces";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
        Updating.Spaces(doc, [.. doc.Objects.GetSelectedObjects(false, false)]));
}
