using System.Drawing;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>Objects as a change would make them, with their colours, to see a change of their looks before it is made.</summary>
internal sealed class MadeObjects(RhinoDoc doc, (Guid Id, (GeometryBase Part, ObjectAttributes Look)[] Parts, Transform Place)[] all) : IDisposable
{
    public IEnumerable<Guid> Ids => all.Select(o => o.Id);

    /// <summary>Their parts, for tests.</summary>
    internal (Guid Id, (GeometryBase Part, ObjectAttributes Look)[] Parts, Transform Place)[] All => all;

    /// <summary>The space that they take.</summary>
    public BoundingBox Box { get; } = all.SelectMany(o => o.Parts.Select(p => p.Part.GetBoundingBox(o.Place))).Aggregate(BoundingBox.Empty, BoundingBox.Union);

    public void Draw(DisplayPipeline display)
    {
        // The mode of the viewport is another one while a picture is taken in some mode.
        bool isShaded = display.DisplayPipelineAttributes.ShadingEnabled;
        foreach ((Guid id, (GeometryBase Part, ObjectAttributes Look)[] parts, Transform place) in all)
        {
            if (doc.Objects.FindId(id) is not { } item || !item.Visible)
            {
                continue;
            }
            display.PushModelTransform(place);
            foreach ((GeometryBase part, ObjectAttributes look) in parts.Where(p => p.Look.Visible && doc.Layers.FindIndex(p.Look.LayerIndex) is { IsVisible: true }))
            {
                Color colour = PartLooks.Colour(look, item, display.Viewport);
                if (part is not Brep solid)
                {
                    PreviewShapes.Draw(display, part, colour);
                    continue;
                }
                if (isShaded)
                {
                    using DisplayMaterial material = new(colour);
                    display.DrawBrepShaded(solid, material);
                }
                display.DrawBrepWires(solid, isShaded ? Color.Black : colour, look.WireDensity);
            }
            display.PopModelTransform();
        }
    }

    public void Dispose()
    {
        foreach ((GeometryBase part, ObjectAttributes look) in all.SelectMany(o => o.Parts))
        {
            part.Dispose();
            look.Dispose();
        }
    }
}
