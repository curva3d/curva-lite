using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Lets solids or other objects of Curva Lite cut objects while they stay where they are: the cut follows when they move, and
/// stays when they are deleted.
/// </summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000004")]
public sealed class AddInterferencesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "AddInterferences";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (SolidPicking.Hosts(doc, "Select objects of Curva Lite to cut") is not { Length: > 0 } hosts
            || SolidPicking.Solids(doc, "Select the solids or objects that cut them", true, hosts) is not { Length: > 0 } cutters)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        List<JsonObject> items = [];
        foreach (Guid host in hosts)
        {
            if (model.Block(host) is not { } block)
            {
                continue;
            }
            List<Brep> inModel = SolidPicking.InModel(block);
            foreach (Guid cutter in cutters.Where(c => c != host))
            {
                List<Brep> shape = doc.Objects.FindId(cutter) is { } item ? SolidPicking.InModel(item) : [];
                if (!SolidPicking.Touch(doc, inModel, shape))
                {
                    RhinoApp.WriteLine("An object does not cross the one it should cut, so it is left as it is.");
                    continue;
                }
                string blob = SolidBlob.Encode(shape, model.Units);
                items.Add(SolidEdits.Item(
                    host, Guid.NewGuid(), CarriedSolids.Interfere, blob, SolidsOnShape.Volume(shape, model.Units.Scale), cutter));
            }
        }
        if (items.Count == 0)
        {
            RhinoApp.WriteLine("Nothing crosses an object, so nothing changed.");
            return Result.Nothing;
        }
        model.Edit(SolidEdits.Attach(items));
        RhinoApp.WriteLine($"{items.Count} cut{(items.Count == 1 ? "" : "s")} made. They follow what cuts.");
        doc.Views.Redraw();
        return Result.Success;
    });
}

/// <summary>Stops objects from being cut by the solids or objects that cut them.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000005")]
public sealed class RemoveInterferencesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "RemoveInterferences";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        if (SolidPicking.Hosts(doc, "Select objects that are cut", item => Cutters(model, item.Id).Length > 0) is not { Length: > 0 } hosts)
        {
            return Result.Cancel;
        }
        if (Ask(doc, hosts.SelectMany(h => Cutters(model, h)).ToHashSet()) is not { } answer)
        {
            return Result.Cancel;
        }
        model.Edit(SolidEdits.RemoveInterferences(hosts, answer.All ? null : answer.Cutters));
        RhinoApp.WriteLine("The cuts are removed.");
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>The objects that cut an object, also those that were deleted since.</summary>
    private static Guid[] Cutters(DocumentModel model, Guid id) =>
        model.Get(id) is { } known && System.Text.Json.JsonDocument.Parse(known.Record.Text).RootElement is var record
        && CarriedSolids.Of(record, known.Frame) is { } carried
            ? [.. carried.Items.Where(i => i.Way == CarriedSolids.Interfere && i.Cutter is not null).Select(i => i.Cutter!.Value)] : [];

    private static (bool All, Guid[] Cutters)? Ask(RhinoDoc doc, HashSet<Guid> known)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.Brep | ObjectType.Extrusion | ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt("Select what cuts them, or All");
        get.SetCustomGeometryFilter((item, _, _) => known.Contains(item.Id));
        get.AcceptNothing(true);
        get.AddOption("All");
        switch (get.GetMultiple(1, 0))
        {
            case GetResult.Object:
                Guid[] picked = [.. get.Objects().Select(o => o.ObjectId)];
                picked.ToList().ForEach(id => doc.Objects.Select(id, false));
                return (false, picked);
            case GetResult.Option or GetResult.Nothing:
                return (true, []);
            default:
                return null;
        }
    }
}
