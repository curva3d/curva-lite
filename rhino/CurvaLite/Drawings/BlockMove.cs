using System.Text.Json.Nodes;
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
    public static bool Has(HandleKind kind) => kind is HandleKind.TableCorner or HandleKind.DrawingPlace or HandleKind.DrawingTitle;

    /// <summary>
    /// The control points of a plan or section drawing besides its corners: its place, and its title. The place of a plan is the middle
    /// of its left edge, so that it does not lie on the first corner; that of a section drawing, which has no area, is its zero.
    /// </summary>
    public static Handle[] Of(PlacedDrawing drawing, bool hasArea)
    {
        Point3d place = drawing.Block.InstanceXform * (hasArea && drawing.Corners() is { Length: 4 } c ? new Point3d(0, (drawing.Block.InstanceXform.TryGetInverse(out Transform back) ? back * c[3] : c[3]).Y / 2, 0) : Point3d.Origin);
        List<Handle> handles = [new Handle(drawing.Block.Id, HandleKind.DrawingPlace, place, Vector3d.Zero)];
        if (TitleCorner(drawing) is { } title)
        {
            handles.Add(new Handle(drawing.Block.Id, HandleKind.DrawingTitle, title, Vector3d.Zero));
        }
        return [.. handles];
    }

    /// <summary>The top left of the letters of the title in the model, or null when it has none.</summary>
    private static Point3d? TitleCorner(PlacedDrawing drawing)
    {
        BoundingBox box = BoundingBox.Empty;
        foreach (RhinoObject part in drawing.Block.InstanceDefinition.GetObjects().Where(o => o.Attributes.Name == nameof(PartKind.Title)))
        {
            box.Union(part.Geometry.GetBoundingBox(true));
        }
        return box.IsValid ? drawing.Block.InstanceXform * new Point3d(box.Min.X, box.Max.Y, 0) : null;
    }

    /// <summary>The control point of an opening elevation: its zero.</summary>
    public static Handle Of(PlacedDrawing drawing) =>
        new(drawing.Block.Id, HandleKind.DrawingPlace, drawing.Block.InstanceXform * Point3d.Origin, Vector3d.Zero);

    public static Result Drag(RhinoDoc doc, Handle handle, bool isMouseDown)
    {
        bool isTable = handle.Kind == HandleKind.TableCorner;
        bool isTitle = handle.Kind == HandleKind.DrawingTitle;
        InstanceObject? block = isTable ? PlacedTable.Find(doc, handle.Id)?.Block : PlacedDrawing.Find(doc, handle.Id)?.Block;
        if (block is null)
        {
            return Result.Nothing;
        }
        Line[] outline = [.. block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Curve>().SelectMany(Segments)
            .Select(l => new Line(block.InstanceXform * l.From, block.InstanceXform * l.To))];
        if (isTitle)
        {
            // Only the title moves, so the outline of the drawing is no help.
            outline = [];
        }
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
        if (isTitle)
        {
            return MoveTitle(doc, PlacedDrawing.Find(doc, handle.Id)!, (to - handle.Place) / Units.Of(doc).Scale);
        }
        doc.Objects.Transform(block.Id, Transform.Translation(to - handle.Place), true);
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>Move the title by this distance in metres of the drawing, which makes the drawing again, in one undo step.</summary>
    private static Result MoveTitle(RhinoDoc doc, PlacedDrawing drawing, Vector3d by)
    {
        JsonArray now = drawing.Record.Settings()["title_offset"] as JsonArray ?? [0.0, 0.0];
        JsonArray moved = [Math.Round(now[0]!.GetValue<double>() + by.X, 9), Math.Round(now[1]!.GetValue<double>() + by.Y, 9)];
        return DrawingMaker.Change(doc, [drawing], "title_offset", moved) ? Result.Success : Result.Failure;
    }

    /// <summary>The straight pieces of a line, or its two ends when it is curved.</summary>
    private static IEnumerable<Line> Segments(Curve curve) =>
        curve.TryGetPolyline(out Polyline line) ? line.GetSegments() ?? [] : [new Line(curve.PointAtStart, curve.PointAtEnd)];
}
