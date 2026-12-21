using CurvaLite.Selection;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Selects the objects of the kind and style of the selected object, or of one picked, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("9140a93f-925a-49e7-9fb8-7e43427f56bb")]
public sealed class SelSameStyleCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSameStyle";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => Selecting.Like(doc, sameStyle: true));
}
