using System.Drawing;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws the guides that a view from aside shows, upright with their labels, and the guides that are drawn over what is in
/// front of them.
/// </summary>
internal sealed class UprightGuides : DisplayConduit
{
    /// <summary>The last guides seen, with their curves and letters, so that a redraw does not make them again.</summary>
    private (string Key, (Curve[] Lines, GeometryBase[] Labels, bool InFront)[] Made) last = ("", []);

    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        // A guide that is drawn in front is drawn in the foreground, over everything.
        if (e.DrawObject && IsInFront(e.RhinoObject))
        {
            e.DrawObject = false;
        }
    }

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (e.RhinoDoc is not { } doc || Models.Find(doc) is not { } model)
        {
            return;
        }
        bool isAside = SectionViews.Live(doc, e.Viewport) is not null || SectionViews.IsElevation(e.Viewport);
        RhinoObject[] inFront = isAside ? [] : [.. model.Objects.Values.Where(t => t is { Kind: ObjectKind.Guide, InFront: true })
            .Select(t => doc.Objects.FindId(t.Record.Id)).OfType<RhinoObject>().Where(o => o.Visible && !SectionViews.Hides(o, e.Viewport))];
        (Curve[] Lines, GeometryBase[] Labels, bool InFront)[] upright = isAside ? Upright(doc, model, e.Viewport) : [];
        if (inFront.Length == 0 && upright.Length == 0)
        {
            return;
        }
        Color colour = doc.Layers.FindName(HomeLayers.Name(ObjectKind.Guide))?.Color ?? Color.Black;
        foreach ((Curve[] lines, GeometryBase[] labels, bool front) in upright)
        {
            e.Display.EnableDepthTesting(!front);
            Array.ForEach(lines, l => e.Display.DrawCurve(l, colour));
            Array.ForEach(labels, l => Draw(e.Display, l, colour));
        }
        e.Display.EnableDepthTesting(false);
        Array.ForEach(inFront, o => e.Display.DrawObject(o));
        e.Display.EnableDepthTesting(true);
    }

    private static bool IsInFront(RhinoObject? item) => item is InstanceObject { Attributes.IsInstanceDefinitionObject: false, Document: { } doc }
        && Models.Find(doc)?.Get(item.Id) is { Kind: ObjectKind.Guide, InFront: true };

    private static void Draw(DisplayPipeline display, GeometryBase part, Color colour)
    {
        switch (part)
        {
            case Hatch hatch:
                display.DrawHatch(hatch, colour, colour);
                break;
            case TextEntity text:
                display.DrawText(text, colour);
                break;
            case Curve curve:
                display.DrawCurve(curve, colour);
                break;
        }
    }

    /// <summary>The upright guides of a view from aside: behind the cut of its live section, if it has one.</summary>
    private (Curve[] Lines, GeometryBase[] Labels, bool InFront)[] Upright(RhinoDoc doc, DocumentModel model, RhinoViewport view)
    {
        Vector3d looks = view.CameraDirection;
        double[]? cut = SectionViews.Limits(doc, view) is [{ } first, ..] ? model.Units.Metres(first.Point) : null;
        DrawnGuide[] seen = model.Core.SeenGuides([looks.X, looks.Y], cut);
        seen = [.. seen.Where(g => doc.Objects.FindId(g.Id) is { Visible: true })];
        string key = $"{doc.RuntimeSerialNumber}:{model.Units.Scale}:{JsonSerializer.Serialize(seen)}";
        if (key != last.Key)
        {
            last = (key, [.. seen.Select(g => Make(doc, model.Units, g))]);
        }
        return last.Made;
    }

    private static (Curve[] Lines, GeometryBase[] Labels, bool InFront) Make(RhinoDoc doc, Units units, DrawnGuide guide)
    {
        Curve[] lines = [.. guide.Lines.Select(l => (Curve)new PolylineCurve(l.Select(units.Point)))];
        GeometryBase[] labels = [.. guide.Labels.SelectMany(label =>
        {
            TagShape shape = TagShape.Make(doc, label.Drawn, units.Scale);
            Transform place = units.Place(label.Frame);
            GeometryBase[] parts = [.. shape.Letters, .. shape.Border is { } border ? (GeometryBase[])[border] : []];
            Array.ForEach(parts, p => p.Transform(place));
            return parts;
        })];
        return (lines, labels, guide.InFront);
    }
}
