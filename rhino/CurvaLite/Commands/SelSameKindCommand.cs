using CurvaLite.Selection;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Selects the objects of the kind of the selected object, or of one picked, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("68ba16c3-f1da-4010-bb7c-bfd95ab09a98")]
public sealed class SelSameKindCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SelSameKind";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => Selecting.Like(doc, sameStyle: false));
}
