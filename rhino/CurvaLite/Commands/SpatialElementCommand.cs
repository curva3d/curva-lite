using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Lets objects close off rooms like walls do, or no longer. The spaces next to them follow at once.</summary>
public abstract class SpatialElementCommand : Command
{
    private protected abstract bool IsSet { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using GetObject get = new() { GeometryFilter = Shapes, SubObjectSelect = false };
        get.SetCommandPrompt(IsSet ? "Select objects that close off rooms" : "Select objects that no longer close off rooms");
        get.SetCustomGeometryFilter((item, _, _) => Can(item) && SpatialElements.Is(item) != IsSet);
        get.GetMultiple(1, 0);
        if (get.CommandResult() != Result.Success)
        {
            return get.CommandResult();
        }
        Guid[] ids = [.. get.Objects().Select(o => o.ObjectId).Distinct()];
        BoundingBox[] boxes = [.. ids.Select(id => doc.Objects.FindId(id).Geometry.GetBoundingBox(true))];
        foreach (Guid id in ids)
        {
            SpatialElements.Set(doc.Objects.FindId(id), IsSet);
        }
        doc.Objects.UnselectAll();
        if (Models.Find(doc) is { } model && Near(model, boxes) is { Length: > 0 } spaces)
        {
            model.Edit(SpaceEdits.Update(spaces, SpatialElements.Around(doc)));
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine((ids.Length, IsSet) switch
        {
            (1, true) => "1 object closes off rooms now.",
            (1, false) => "1 object no longer closes off rooms.",
            (int count, true) => $"{count} objects close off rooms now.",
            (int count, false) => $"{count} objects no longer close off rooms.",
        });
        return Result.Success;
    });

    private const ObjectType Shapes = ObjectType.Curve | ObjectType.Surface | ObjectType.PolysrfFilter | ObjectType.Extrusion
        | ObjectType.SubD | ObjectType.Mesh | ObjectType.InstanceReference;

    /// <summary>Walls, curtain walls and columns close off rooms by themselves, and what is in a wall or only a sign never does.</summary>
    private static bool Can(RhinoObject item) => DrawingRecord.Read(item) is null
        && ObjectRecord.Read(item)?.Kind is null or ObjectKind.Slab or ObjectKind.Beam or ObjectKind.Stair or ObjectKind.Railing;

    /// <summary>The spaces that these boxes touch, and those in rooms that are not closed, as these can be closed now.</summary>
    private static Guid[] Near(DocumentModel model, BoundingBox[] boxes)
    {
        double unit = model.Units.Scale;
        bool Touches(Tracked space)
        {
            BoundingBox own = new(space.Space!.Rings.SelectMany(r => r).Select(p => model.Units.Place(space.Frame) * model.Units.Point(p)));
            double height = space.Record.Settings()["height"]!.GetValue<double>() * unit;
            own.Inflate(0.05 * unit, 0.05 * unit, 0);
            own.Max = new Point3d(own.Max.X, own.Max.Y, own.Min.Z + height);
            return Array.Exists(boxes, b => BoundingBox.Intersection(own, b).IsValid);
        }
        return [.. model.Objects.Values.Where(o => o.Kind == ObjectKind.Space && o.Record.FillsRoom() && (o.Space!.Rings.Length == 0 || Touches(o)))
            .Select(o => o.Record.Id)];
    }
}
