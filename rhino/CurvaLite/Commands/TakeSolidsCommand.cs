using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Takes closed solids into objects of Curva Lite: their volume is added to the object or taken from it. The solid is no
/// object of its own after that; it moves with the object.
/// </summary>
public abstract class TakeSolidsCommand : Command
{
    private protected abstract string Way { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        bool isAdded = Way == CarriedSolids.Add;
        if (SolidPicking.Hosts(doc, "Select objects of Curva Lite") is not { Length: > 0 } hosts
            || SolidPicking.Solids(doc, isAdded ? "Select closed solids to add" : "Select closed solids to subtract", false, hosts)
                is not { Length: > 0 } solids)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        List<JsonObject> items = [];
        HashSet<Guid> taken = [];
        foreach (Guid host in hosts)
        {
            if (model.Get(host) is not { } known || model.Block(host) is not { } block)
            {
                continue;
            }
            List<Brep> inModel = SolidPicking.InModel(block);
            foreach (Guid id in solids)
            {
                Brep? solid = doc.Objects.FindId(id) is { } item ? SolidPicking.PlainSolid(item) : null;
                if (solid is null)
                {
                    continue;
                }
                if (!SolidPicking.Touch(doc, inModel, [solid]))
                {
                    RhinoApp.WriteLine("A solid does not touch the object, so it is left as it is.");
                    continue;
                }
                string blob = SolidPicking.InFrame(solid, known.Frame, model.Units, model.UnitsOf(host));
                items.Add(SolidEdits.Item(host, Guid.NewGuid(), Way, blob, SolidsOnShape.Volume([solid], model.Units.Scale)));
                taken.Add(id);
            }
        }
        if (items.Count == 0)
        {
            RhinoApp.WriteLine("No solid touches an object, so nothing changed.");
            return Result.Nothing;
        }
        model.Edit(SolidEdits.Attach(items));
        foreach (Guid id in taken)
        {
            doc.Objects.Delete(id, true);
        }
        RhinoApp.WriteLine($"{items.Count} solid{(items.Count == 1 ? "" : "s")} {(isAdded ? "added to" : "subtracted from")} the objects.");
        doc.Views.Redraw();
        return Result.Success;
    });
}

/// <summary>Adds the volume of closed solids to objects of Curva Lite.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000001")]
public sealed class AddSolidsCommand : TakeSolidsCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "AddSolids";

    private protected override string Way => CarriedSolids.Add;
}

/// <summary>Takes the volume of closed solids away from objects of Curva Lite.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000002")]
public sealed class SubtractSolidsCommand : TakeSolidsCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SubtractSolids";

    private protected override string Way => CarriedSolids.Subtract;
}
