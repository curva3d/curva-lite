using CurvaLite.Commands;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>The control point of a table: its top left corner, which moves the whole table.</summary>
internal static class TableCorner
{
    public static Result Drag(RhinoDoc doc, Handle handle, bool isMouseDown)
    {
        if (PlacedTable.Find(doc, handle.Id) is not { } table)
        {
            return Result.Nothing;
        }
        Line[] outline = [.. table.Block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<LineCurve>()
            .Select(c => new Line(table.Block.InstanceXform * c.PointAtStart, table.Block.InstanceXform * c.PointAtEnd))];
        using PreviewConduit preview = new(doc);
        using PreviewGetPoint get = new("New corner of the table", preview, (p, to, _) =>
            p.Show([.. outline.Select(l => new Line(l.From + (to - handle.Place), l.To + (to - handle.Place)))]));
        get.SetBasePoint(handle.Place, true);
        if (get.Pick(isMouseDown, handle.Place, doc.ModelAbsoluteTolerance) is not { } to)
        {
            return Result.Cancel;
        }
        preview.Clear();
        doc.Objects.Transform(table.Block.Id, Transform.Translation(to - handle.Place), true);
        doc.Views.Redraw();
        return Result.Success;
    }
}
