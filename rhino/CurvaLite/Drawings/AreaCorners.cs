using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Drawings;

/// <summary>The control points of a plan drawing: the corners of its area.</summary>
internal static class AreaCorners
{
    private static readonly HandleKind[] Kinds =
        [HandleKind.AreaCorner1, HandleKind.AreaCorner2, HandleKind.AreaCorner3, HandleKind.AreaCorner4];

    public static Handle[] Of(PlacedDrawing drawing) => Outline(drawing) is { Length: > 0 } points
        ? [.. points.Select((at, i) => new Handle(drawing.Block.Id, HandleKind.AreaPoint, at, Vector3d.Zero) { OfPath = (i, $"Point{i + 1}") })]
        : [.. drawing.Corners().Zip(Kinds, (at, kind) => new Handle(drawing.Block.Id, kind, at, Vector3d.Zero))];

    public static bool Has(HandleKind kind) => kind == HandleKind.AreaPoint || Kinds.Contains(kind);

    /// <summary>The points of the curve that an area came from, where the drawing lies. Empty for a rectangle.</summary>
    private static Point3d[] Outline(PlacedDrawing drawing)
    {
        using System.Text.Json.JsonDocument record = System.Text.Json.JsonDocument.Parse(drawing.Record.Text);
        if (!record.RootElement.TryGetProperty("outline", out System.Text.Json.JsonElement outline) || outline.ValueKind != System.Text.Json.JsonValueKind.Array
            || outline.GetArrayLength() < 3 || !record.RootElement.TryGetProperty("area", out System.Text.Json.JsonElement area))
        {
            return [];
        }
        double unit = (drawing.Record.Unit ?? Units.Of(drawing.Block.Document).Scale) * drawing.Record.Scale;
        (double x, double y) = (area[0][0].GetDouble(), area[0][1].GetDouble());
        return [.. outline.EnumerateArray().Select(p => drawing.Block.InstanceXform * new Point3d((p[0].GetDouble() - x) * unit, (p[1].GetDouble() - y) * unit, 0))];
    }

    /// <summary>Drag a corner in the plane of the drawing, and make the drawing again.</summary>
    /// <exception cref="CoreException">The area is too small, or the level is gone.</exception>
    public static Result Drag(RhinoDoc doc, Handle handle, bool isMouseDown)
    {
        if (PlacedDrawing.Find(doc, handle.Id) is not { } drawing)
        {
            return Result.Nothing;
        }
        bool isPoint = handle.Kind == HandleKind.AreaPoint;
        int corner = isPoint ? handle.OfPath.Number : Array.IndexOf(Kinds, handle.Kind);
        Transform back = drawing.Block.InstanceXform.TryGetInverse(out Transform inverse) ? inverse : Transform.Identity;
        Point3d opposite = isPoint ? Point3d.Origin : back * drawing.Corners()[(corner + 2) % 4];
        Point3d[] outline = isPoint ? Outline(drawing) : [];
        using PreviewConduit preview = new(doc);
        using PreviewGetPoint get = new("New corner of the area", preview, (_, to, _) => preview.Show(isPoint ? Around(outline, corner, to) : Edges(opposite, back * to, drawing)));
        get.SetBasePoint(handle.Place, true);
        get.Constrain(drawing.Plane(), false);
        if (get.Pick(isMouseDown, handle.Place, doc.ModelAbsoluteTolerance) is not { } chosen)
        {
            return Result.Cancel;
        }
        preview.Clear();
        Point3d to = back * chosen;
        RhinoApp.SetCommandPromptMessage("Making the drawing again. Press Esc to stop");
        System.Text.Json.Nodes.JsonObject edit = DrawingEdits.MoveCorner(corner, to.X * drawing.Metre, to.Y * drawing.Metre);
        if (DrawingMaker.Make(doc, drawing, edit) is not { } made)
        {
            return Result.Cancel;
        }
        DrawingMaker.Write(doc, drawing, made);
        return Result.Success;
    }

    private static Line[] Around(Point3d[] points, int moved, Point3d to)
    {
        Polyline shape = new(points.Select((p, i) => i == moved ? to : p));
        shape.Add(shape[0]);
        return shape.GetSegments();
    }

    private static Line[] Edges(Point3d a, Point3d b, PlacedDrawing drawing)
    {
        Polyline edge = new([a, new Point3d(b.X, a.Y, 0), b, new Point3d(a.X, b.Y, 0), a]);
        edge.Transform(drawing.Block.InstanceXform);
        return edge.GetSegments();
    }
}
