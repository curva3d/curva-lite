using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Makes a wall of a closed solid. A flat open curve says where its doors and windows go.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000006")]
public sealed class WallFromSolidCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "WallFromSolid";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (SolidPicking.Solids(doc, "Select a closed solid") is not { Length: > 0 } solids)
        {
            return Result.Cancel;
        }
        Guid solidId = solids[0];
        if (PickCurve(doc) is not { } curveId || doc.Objects.FindId(curveId)?.Geometry is not Curve curve
            || doc.Objects.FindId(solidId) is not { } item || SolidPicking.PlainSolid(item) is not { } solid)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        Units units = model.Units;
        double[] start = units.Metres(curve.PointAtStart), end = units.Metres(curve.PointAtEnd);
        double length = Math.Sqrt(Math.Pow(end[0] - start[0], 2) + Math.Pow(end[1] - start[1], 2));
        if (length < 0.01)
        {
            RhinoApp.WriteLine("The curve is too short for a wall.");
            return Result.Failure;
        }
        double height = Math.Max(solid.GetBoundingBox(true).Max.Z / units.Scale - start[2], 0.01);
        JsonObject settings = model.Last.For(ObjectKind.Wall);
        (settings["elevation"], settings["height"]) = (start[2], height);
        Guid wall = Guid.NewGuid();
        Frame frame = new([start[0], start[1], start[2]], [(end[0] - start[0]) / length, (end[1] - start[1]) / length]);
        string blob = SolidPicking.InFrame(solid, frame, units);
        model.Edit(
            Edits.AddWall(wall, start, end, settings),
            SolidEdits.Attach([SolidEdits.Item(wall, Guid.NewGuid(), CarriedSolids.Base, blob, SolidsOnShape.Volume([solid], units.Scale), size: [length, height])]));
        doc.Objects.Delete(solidId, true);
        RhinoApp.WriteLine("The solid is a wall now. Doors and windows go along its curve.");
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>A flat open curve that is straight, the base of the wall.</summary>
    private static Guid? PickCurve(RhinoDoc doc)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.Curve, SubObjectSelect = false };
        get.SetCommandPrompt("Select the base curve, flat and open");
        get.SetCustomGeometryFilter((item, _, _) => item.Geometry is Curve { IsClosed: false } curve && curve.IsPlanar() && IsStraight(curve));
        if (get.Get() != GetResult.Object)
        {
            return null;
        }
        Guid picked = get.Object(0).ObjectId;
        doc.Objects.Select(picked, false);
        return picked;
    }

    private static bool IsStraight(Curve curve) =>
        curve.IsLinear(1e-6) || (curve.TryGetPolyline(out Polyline line) && line.Count == 2);
}

/// <summary>Gives a wall the shape of a closed solid. The wall keeps its own line for its doors and windows.</summary>
[System.Runtime.InteropServices.Guid("a1d5c0de-50b1-4d15-9a5e-000000000007")]
public sealed class WallSetCustomSolidCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "WallSetCustomSolid";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, ObjectKind.Wall) is not { } wall
            || SolidPicking.Solids(doc, "Select a closed solid for its shape") is not { Length: > 0 } solids)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        if (model.Get(wall) is not { WallHandles: { } handles } known
            || doc.Objects.FindId(solids[0]) is not { } item || SolidPicking.PlainSolid(item) is not { } solid)
        {
            return Result.Cancel;
        }
        double length = known.Length, height = handles.Top[2] - handles.Start[2];
        string blob = SolidPicking.InFrame(solid, known.Frame, model.Units, model.UnitsOf(wall));
        model.Edit(SolidEdits.Attach([SolidEdits.Item(
            wall, Guid.NewGuid(), CarriedSolids.Base, blob, SolidsOnShape.Volume([solid], model.Units.Scale), size: [length, height])]));
        doc.Objects.Delete(solids[0], true);
        RhinoApp.WriteLine("The wall has the shape of the solid now.");
        doc.Views.Redraw();
        return Result.Success;
    });
}
