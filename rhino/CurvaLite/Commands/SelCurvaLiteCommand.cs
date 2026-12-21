using CurvaLite.Selection;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Selects all objects of Curva Lite in the model, hidden and locked ones left out.</summary>
[System.Runtime.InteropServices.Guid("032bc49b-4304-4b76-884b-8249bd973fc5")]
public sealed class SelCurvaLiteCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SelCurvaLite";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => Selecting.Select(doc, Selecting.Candidates(doc), "object", "objects"));
}
