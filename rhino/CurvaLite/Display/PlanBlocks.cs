using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Shows the block for plans of furniture and elements in floor plans, in the place of their block for the model. In every
/// other view the block for the model shows. An object that has a block for plans only shows nothing else in plans, and
/// nothing in the other views but its marker.
/// </summary>
internal sealed class PlanBlocks : DisplayConduit
{
    /// <summary>
    /// What replaces the block for the model of an object in a view: the objects of its block for plans and where they go.
    /// Null where the model block shows as it is: in every view that is no floor plan, and for what has no block for plans.
    /// </summary>
    public static (RhinoObject[] Parts, Transform Place)? For(InstanceObject item, RhinoViewport viewport)
    {
        if (item is not { Attributes.IsInstanceDefinitionObject: false, Document: { } doc }
            || !LevelViews.IsPlan(viewport) || Models.Find(doc)?.Get(item.Id) is not { Blocks.Plan: { } name } known
            || known.Kind is ObjectKind.Annotation || doc.InstanceDefinitions.Find(name) is not { } plan)
        {
            return null;
        }
        // The block for plans is as large as the one for the model, and stands where it stands.
        double[] size = known.BlockScale ?? [1, 1, 1];
        return (plan.GetObjects(), item.InstanceXform * Transform.Scale(Plane.WorldXY, size[0], size[1], size[2]));
    }

    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (!e.DrawObject || e.RhinoObject is not InstanceObject item || For(item, e.Viewport) is not { } shown)
        {
            return;
        }
        e.DrawObject = false;
        foreach (RhinoObject part in shown.Parts)
        {
            e.Display.DrawObject(part, shown.Place);
        }
    }
}
