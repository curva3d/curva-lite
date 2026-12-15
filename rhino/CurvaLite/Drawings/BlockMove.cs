using CurvaLite.Commands;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>The control point that moves a whole block: the top left corner of a table, or the bottom middle of an opening elevation.</summary>
internal static class BlockMove
{
    public static bool Has(HandleKind kind) => kind is HandleKind.TableCorner or HandleKind.DrawingPlace;

    /// <summary>The control point of an opening elevation: its zero.</summary>
    public static Handle Of(PlacedDrawing drawing) =>
        new(drawing.Block.Id, HandleKind.DrawingPlace, drawing.Block.InstanceXform * Point3d.Origin, Vector3d.Zero);

    public static Result Drag(RhinoDoc doc, Handle handle, bool isMouseDown)
    {
        bool isTable = handle.Kind == HandleKind.TableCorner;
        InstanceObject? block = isTable ? PlacedTable.Find(doc, handle.Id)?.Block : PlacedDrawing.Find(doc, handle.Id)?.Block;
        if (block is null)
        {
            return Result.Nothing;
        }
        Line[] outline = [.. block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Curve>().SelectMany(Segments)
            .Select(l => new Line(block.InstanceXform * l.From, block.InstanceXform * l.To))];
        using PreviewConduit preview = new(doc);
        string prompt = isTable ? "New corner of the table" : "New place of the drawing";
        using PreviewGetPoint get = new(prompt, preview, (p, to, _) =>
            p.Show([.. outline.Select(l => new Line(l.From + (to - handle.Place), l.To + (to - handle.Place)))]));
        get.SetBasePoint(handle.Place, true);
        if (get.Pick(isMouseDown, handle.Place, doc.ModelAbsoluteTolerance) is not { } to)
        {
            return Result.Cancel;
        }
        preview.Clear();
        doc.Objects.Transform(block.Id, Transform.Translation(to - handle.Place), true);
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>The straight pieces of a line, or its two ends when it is curved.</summary>
    private static IEnumerable<Line> Segments(Curve curve) =>
        curve.TryGetPolyline(out Polyline line) ? line.GetSegments() ?? [] : [new Line(curve.PointAtStart, curve.PointAtEnd)];
}
