using Rhino;
using Rhino.Display;
using Rhino.DocObjects;

namespace CurvaLite.Display;

/// <summary>
/// Parts of a door or window of a Grasshopper style that are ticked for plan only show in floor plans and in no
/// other view, and parts that are not ticked for plan show everywhere but in floor plans. They are all parts of its
/// block, so that the file keeps them, and are left out here.
/// </summary>
internal sealed class PlanOnlyParts : DisplayConduit
{
    /// <summary>The user text on a part of a block that shows in floor plans only.</summary>
    public const string Key = "CurvaLite.PlanOnly";

    /// <summary>The user text on a part of a block that no floor plan shows.</summary>
    public const string ModelKey = "CurvaLite.ModelOnly";

    /// <summary>Whether a view or a drawing leaves a part of a block out.</summary>
    public static bool LeftOut(RhinoObject part, bool isPlan) => part.Attributes.GetUserString(isPlan ? ModelKey : Key) == "1";

    /// <summary>
    /// The parts that a view shows of an object, when it leaves some out: null where the block shows as it is.
    /// </summary>
    public static RhinoObject[]? Shown(InstanceObject item, RhinoViewport viewport)
    {
        if (item is not { Attributes.IsInstanceDefinitionObject: false, Document: { } doc }
            || Models.Find(doc)?.Get(item.Id) is not { Kind: ObjectKind.Door or ObjectKind.Window })
        {
            return null;
        }
        bool isPlan = LevelViews.IsPlan(viewport);
        return PartLooks.Shown(item).Any(p => LeftOut(p, isPlan)) ? [.. PartLooks.Shown(item).Where(p => !LeftOut(p, isPlan))] : null;
    }

    /// <summary>The parts of a block that a view shows, for what looks for them under the mouse or draws them.</summary>
    public static IEnumerable<RhinoObject> Visible(InstanceObject item, RhinoViewport viewport) => Shown(item, viewport) ?? PartLooks.Shown(item);

    /// <summary>Whether a view leaves parts of an object out.</summary>
    public static bool LeavesOut(RhinoObject item, RhinoViewport viewport) => item is InstanceObject block && Shown(block, viewport) is not null;

    /// <summary>Whether a view leaves parts of any door or window out.</summary>
    public static bool LeavesOut(RhinoDoc doc, RhinoViewport viewport) => Models.Find(doc) is { } model
        && model.Objects.Values.Where(o => o.Kind is ObjectKind.Door or ObjectKind.Window)
            .Any(o => model.Block(o.Record.Id) is { } block && LeavesOut(block, viewport));

    /// <summary>Draw an object, or the parts of it that the view shows.</summary>
    public static void Draw(DisplayPipeline display, RhinoObject item, RhinoViewport viewport)
    {
        if (item is InstanceObject block && Shown(block, viewport) is { } parts)
        {
            foreach (RhinoObject part in parts)
            {
                display.DrawObject(part, block.InstanceXform);
            }
            return;
        }
        display.DrawObject(item);
    }

    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (!e.DrawObject || e.RhinoObject is not InstanceObject item || Shown(item, e.Viewport) is not { } parts)
        {
            return;
        }
        e.DrawObject = false;
        foreach (RhinoObject part in parts)
        {
            e.Display.DrawObject(part, item.InstanceXform);
        }
    }
}
