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
        Updating.Tables(doc, [.. doc.Objects.GetSelectedObjects(false, false)]));
}
