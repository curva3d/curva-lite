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

    public static Handle[] Of(PlacedDrawing drawing) =>
        [.. drawing.Corners().Zip(Kinds, (at, kind) => new Handle(drawing.Block.Id, kind, at, Vector3d.Zero))];

    public static bool Has(HandleKind kind) => Kinds.Contains(kind);

    /// <summary>Drag a corner in the plane of the drawing, and make the drawing again.</summary>
    /// <exception cref="CoreException">The area is too small, or the level is gone.</exception>
    public static Result Drag(RhinoDoc doc, Handle handle, bool isMouseDown)
    {
        if (PlacedDrawing.Find(doc, handle.Id) is not { } drawing)
        {
            return Result.Nothing;
        }
        int corner = Array.IndexOf(Kinds, handle.Kind);
        Transform back = drawing.Block.InstanceXform.TryGetInverse(out Transform inverse) ? inverse : Transform.Identity;
        Point3d opposite = back * drawing.Corners()[(corner + 2) % 4];
        using PreviewConduit preview = new(doc);
        using PreviewGetPoint get = new("New corner of the area", preview, (_, to, _) => preview.Show(Edges(opposite, back * to, drawing)));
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

    private static Line[] Edges(Point3d a, Point3d b, PlacedDrawing drawing)
    {
        Polyline edge = new([a, new Point3d(b.X, a.Y, 0), b, new Point3d(a.X, b.Y, 0), a]);
        edge.Transform(drawing.Block.InstanceXform);
        return edge.GetSegments();
    }
}
