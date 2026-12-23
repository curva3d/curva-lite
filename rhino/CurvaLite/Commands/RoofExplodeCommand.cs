using CurvaLite.Core;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Explodes a roof made from surfaces into one roof slab for each face. The roof stays where it is.</summary>
[System.Runtime.InteropServices.Guid("b326f692-33ee-410c-8ffe-0da776c374a2")]
public sealed class RoofExplodeCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "RoofExplode";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid? roof = ObjectPicking.One(doc, ObjectKind.Roof);
        if (roof is not { } id || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        // The core refuses a roof over a rectangle, with the reason, and the roof stays: Guarded says it.
        model.Edit(Edits.ExplodeRoof(id));
        doc.Views.Redraw();
        return Result.Success;
    });
}
