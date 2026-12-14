using Rhino.Display;
using Rhino.DocObjects;

namespace CurvaLite.Display;

/// <summary>Leaves out the tags that a view does not show, also in a view without a cut or hidden levels.</summary>
internal sealed class HiddenTags : DisplayConduit
{
    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (e.DrawObject && e.RhinoObject is InstanceObject { Attributes.IsInstanceDefinitionObject: false, Document: { } doc } item
            && Models.Find(doc)?.Get(item.Id)?.Kind == ObjectKind.Tag && SectionViews.Hides(item, e.Viewport))
        {
            e.DrawObject = false;
        }
    }
}
