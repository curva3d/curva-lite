using CurvaLite.Commands;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Selection;

/// <summary>The base of the commands that select every object of one kind. Each one says only which kind it is.</summary>
public abstract class SelectKindCommand : ModelCommand
{
    /// <summary>The kind of object that the command selects.</summary>
    private protected abstract SelectionKind Kind { get; }

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => Selecting.OfKind(doc, Kind));
}
