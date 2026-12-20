using System.Drawing;
using CurvaLite.Commands;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.UI;

namespace CurvaLite.Display;

/// <summary>Shows the control points of the wall or door that is selected, and starts a drag on them.</summary>
internal sealed class Handles : MouseCallback
{
    private const double PickDistance = 7;

    private static readonly Handles Mouse = new();
    private static readonly Drawing Conduit = new();
    private static readonly PlanLines Lines = new();

    public static void Start()
    {
        Mouse.Enabled = true;
        Conduit.Enabled = true;
    }

    /// <summary>The control points that are shown now: those of one selected object.</summary>
    public static Handle[] Shown(RhinoDoc? doc)
    {
        if (doc is null || Models.Find(doc) is not { } model)
        {
            return [];
        }
        RhinoObject[] selected = [.. doc.Objects.GetSelectedObjects(false, false).Take(2)];
        if (selected.Length != 1)
        {
            return [];
        }
        return model.Get(selected[0].Id) is { } item ? Handle.Of(item, model.Units)
            : PlacedDrawing.Of(selected[0]) is { } drawing ? (drawing.Record.IsElevation ? [BlockMove.Of(drawing)] : AreaCorners.Of(drawing))
            : PlacedTable.Of(selected[0]) is { } table ? [new Handle(table.Block.Id, HandleKind.TableCorner, table.Corner, Vector3d.Zero)] : [];
    }

    /// <summary>The same for one view. An object that is wholly hidden there has none. A beam above the cut of a plan shows as a line.</summary>
    public static Handle[] Shown(RhinoDoc? doc, RhinoViewport viewport) => Shown(doc) is { Length: > 0 } all
        && doc!.Objects.FindId(all[0].Id) is { } item && (SeenSpace.Shows(item, viewport) || Lines.HasAbove(doc, viewport, item.Id)) ? all : [];

    /// <summary>The control point at a place in a view.</summary>
    public static Handle? Hit(RhinoDoc doc, RhinoViewport viewport, System.Drawing.Point pixel)
    {
        Point3d cursor = new(pixel.X, pixel.Y, 0);
        return Shown(doc, viewport)
            .Select(h => (Handle: h, Line: h.OnScreen(viewport)))
            .Where(h => h.Line is not null)
            .Select(h => (h.Handle, Distance: h.Line!.Value.DistanceTo(cursor, true)))
            .Where(h => h.Distance <= PickDistance)
            .OrderBy(h => h.Distance).Select(h => h.Handle).FirstOrDefault();
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseCallbackEventArgs e)
    {
        if (e.MouseButton != MouseButton.Left || e.ShiftKeyDown || e.CtrlKeyDown || Command.InCommand()
            || e.View?.Document is not { } doc)
        {
            return;
        }
        if (Hit(doc, e.View.ActiveViewport, e.ViewportPoint) is { } handle)
        {
            e.Cancel = true;
            DragControlPointCommand.Start(doc, handle);
        }
    }

    /// <summary>Draws them above everything else.</summary>
    private sealed class Drawing : DisplayConduit
    {
        /// <inheritdoc/>
        protected override void DrawOverlay(DrawEventArgs e)
        {
            // A command that draws has its own preview.
            if (Command.InCommand() || e.Display.IsPrinting || e.Viewport.ParentView is null)
            {
                return;
            }
            Color color = Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor;
            foreach (Handle handle in Shown(e.RhinoDoc, e.Viewport))
            {
                if (handle.OnScreen(e.Viewport) is not { } line)
                {
                    continue;
                }
                if (handle.Direction.IsZero)
                {
                    e.Display.DrawPoint(handle.Place, PointStyle.RoundControlPoint, 5, color);
                }
                else
                {
                    DrawArrow(e.Display, line, color);
                }
            }
        }

        private static void DrawArrow(DisplayPipeline display, Line line, Color color)
        {
            Vector3d back = line.From - line.To;
            back.Unitize();
            Vector3d side = new(-back.Y, back.X, 0);
            (PointF tip, PointF left, PointF right) =
                (Pixel(line.To), Pixel(line.To + (back * 10) + (side * 6)), Pixel(line.To + (back * 10) - (side * 6)));
            display.Draw2dLine(Pixel(line.From), tip, color, 3);
            display.Draw2dLine(tip, left, color, 3);
            display.Draw2dLine(tip, right, color, 3);
        }

        private static PointF Pixel(Point3d p) => new((float)p.X, (float)p.Y);
    }
}