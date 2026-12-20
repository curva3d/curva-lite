using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Copies doors, windows or openings of one wall along that wall and upwards. The numbers count the ones that are there
/// already. Enter at the first number ends it. All copies are one undo step.
/// </summary>
[System.Runtime.InteropServices.Guid("4d2a9e61-3b7c-4f85-8c14-9a6e0b1d5c03")]
public sealed class OpeningArrayCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "OpeningArray";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using GetObject pick = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        pick.SetCommandPrompt("Select doors, windows or openings in one wall");
        pick.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item) is { Kind: ObjectKind.Door or ObjectKind.Window or ObjectKind.Opening });
        pick.EnablePreSelect(true, true);
        if (pick.GetMultiple(1, 0) != GetResult.Object)
        {
            return Result.Cancel;
        }
        Guid[] ids = [.. pick.Objects().Select(o => o.ObjectId)];
        if (Count(doc, "Number along the wall") is not { } along)
        {
            return Result.Cancel;
        }
        if (Count(doc, "Number upwards") is not { } up)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        double scale = model.Units.Scale;
        Vector3d wall = Along(doc, model, ids);
        double alongBy = 0, upBy = 0;
        if (along > 1)
        {
            if (Distance(doc, "along the wall", wall, scale) is not { } by)
            {
                return Result.Cancel;
            }
            alongBy = by;
        }
        if (up > 1)
        {
            if (Distance(doc, "upwards", Vector3d.ZAxis, scale) is not { } by)
            {
                return Result.Cancel;
            }
            upBy = by;
        }
        Guid[] copies = [.. Enumerable.Range(0, (((along * up) - 1) * ids.Length)).Select(_ => Guid.NewGuid())];
        model.Edit([HoleEdits.Array(ids, copies, along, alongBy, up, upBy)]);
        doc.Views.Redraw();
        RhinoApp.WriteLine($"{copies.Length} copies.");
        return Result.Success;
    });

    private static int? Count(RhinoDoc doc, string prompt)
    {
        using GetInteger get = new();
        get.SetCommandPrompt(prompt);
        get.SetLowerLimit(1, false);
        // Enter ends the command: there is no starting value.
        get.AcceptNothing(false);
        return get.Get() == GetResult.Number ? get.Number() : null;
    }

    /// <summary>The direction of the wall of the first object, so that a distance along it has a sign.</summary>
    private static Vector3d Along(RhinoDoc doc, DocumentModel model, Guid[] ids)
    {
        Guid? wall = ids.Select(id => model.Get(id)?.Record.Host()).FirstOrDefault(h => h is not null);
        if (wall is { } host && doc.Objects.FindId(host) is InstanceObject item)
        {
            Vector3d x = item.InstanceXform * Vector3d.XAxis;
            x.Z = 0;
            if (x.Unitize())
            {
                return x;
            }
        }
        return Vector3d.XAxis;
    }

    /// <summary>Click a base point and then another one, or type the distance. In metres, with a sign along the direction.</summary>
    private static double? Distance(RhinoDoc doc, string where, Vector3d direction, double scale)
    {
        using GetPoint start = new();
        start.SetCommandPrompt($"Base point for the distance {where}");
        if (start.Get() != GetResult.Point)
        {
            return null;
        }
        using GetPoint end = new();
        end.SetCommandPrompt("Click or type the distance");
        end.SetBasePoint(start.Point(), true);
        end.DrawLineFromPoint(start.Point(), true);
        end.AcceptNumber(true, true);
        return end.Get() switch
        {
            GetResult.Number => end.Number() / scale,
            GetResult.Point => (end.Point() - start.Point()) * direction / scale,
            _ => null,
        };
    }
}
