using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Makes the solids that were added to or subtracted from an object ordinary Rhino solids again, where they are.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000003")]
public sealed class ExtractSolidsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ExtractSolids";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        bool Has(Rhino.DocObjects.RhinoObject item) => Taken(model, item.Id).Length > 0;
        if (SolidPicking.Hosts(doc, "Select objects with added or subtracted solids", Has) is not { Length: > 0 } hosts)
        {
            return Result.Cancel;
        }
        int count = 0;
        foreach (Guid host in hosts)
        {
            CarriedSolid[] all = Taken(model, host);
            if (model.Get(host) is not { } known || (all.Length == 1 ? [all[0].Id] : SolidChoice.Pick(model, known, all)) is not { } which)
            {
                return Result.Cancel;
            }
            List<Brep> back = [];
            foreach (CarriedSolid solid in all.Where(s => which.Contains(s.Id)))
            {
                List<Brep> parts = SolidBlob.Decode(solid.Solid, model.UnitsOf(host));
                parts.ForEach(p => p.Transform(model.Units.Place(known.Frame)));
                back.AddRange(parts);
            }
            model.Edit(SolidEdits.Extract([host], which));
            back.ForEach(b => doc.Objects.AddBrep(b));
            count += back.Count;
        }
        RhinoApp.WriteLine($"{count} solid{(count == 1 ? "" : "s")} are Rhino objects again.");
        doc.Views.Redraw();
        return Result.Success;
    });

    private static CarriedSolid[] Taken(DocumentModel model, Guid id) =>
        model.Get(id) is { } known && System.Text.Json.JsonDocument.Parse(known.Record.Text).RootElement is var record
        && CarriedSolids.Of(record, known.Frame) is { } carried
            ? [.. carried.Items.Where(i => i.Way is CarriedSolids.Add or CarriedSolids.Subtract)] : [];
}
