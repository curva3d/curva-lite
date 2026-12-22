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

    /// <summary>The documents where Rhino's own <c>PointsOn</c> was used: the points of all selected objects show.</summary>
    private static readonly Dictionary<uint, Guid[]> AllShown = [];

    /// <summary>The points that were picked with Shift, to be moved together.</summary>
    private static readonly HashSet<(Guid Id, string Name)> Picked = [];

    /// <summary>Whether the points of all selected objects show.</summary>
    internal static bool IsShowingAll(RhinoDoc? doc) => doc is not null && AllShown.ContainsKey(doc.RuntimeSerialNumber);

    /// <summary>Pick a point to move together with others, or let go of it.</summary>
    internal static void TogglePicked(Handle point)
    {
        if (!Picked.Remove((point.Id, point.Name)))
        {
            Picked.Add((point.Id, point.Name));
        }
    }

    /// <summary>The points that were picked together.</summary>
    internal static IReadOnlyCollection<(Guid Id, string Name)> PickedPoints => Picked;

    /// <summary>Show or hide the points of all selected objects, as <c>PointsOn</c> and <c>PointsOff</c> do.</summary>
    internal static void ShowAll(RhinoDoc doc, bool isOn)
    {
        if (isOn)
        {
            // Rhino lets go of objects without points of its own, so those that were selected are kept here.
            AllShown[doc.RuntimeSerialNumber] = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id)];
        }
        else
        {
            AllShown.Remove(doc.RuntimeSerialNumber);
            Picked.Clear();
        }
    }

    public static void Start()
    {
        Mouse.Enabled = true;
        Conduit.Enabled = true;
        Command.BeginCommand += (_, e) =>
        {
            if (e.Document is { } doc && e.CommandEnglishName is "PointsOn" or "PointsOff")
            {
                ShowAll(doc, e.CommandEnglishName == "PointsOn");
            }
        };
        // Picking other objects with the mouse ends it, as the points belong to what was selected.
        RhinoDoc.SelectObjects += (_, e) =>
        {
            if (!Command.InCommand() && IsShowingAll(e.Document))
            {
                ShowAll(e.Document, false);
            }
        };
    }

    /// <summary>The control points that are shown now: those of one selected object.</summary>
    public static Handle[] Shown(RhinoDoc? doc)
    {
        if (doc is null || Models.Find(doc) is not { } model)
        {
            return [];
        }
        RhinoObject[] selected = IsShowingAll(doc)
            ? [.. AllShown[doc.RuntimeSerialNumber].Select(doc.Objects.FindId).OfType<RhinoObject>()]
            : [.. doc.Objects.GetSelectedObjects(false, false).Take(2)];
        if (selected.Length > 1 && IsShowingAll(doc))
        {
            // PointsOn: the points of every selected object of Curva Lite show together.
            return [.. selected.Select(s => model.Get(s.Id)).OfType<Tracked>().SelectMany(i => Handle.Of(i, model.Units))];
        }
        if (selected.Length != 1)
        {
            return [];
        }
        return model.Get(selected[0].Id) is { } item ? Handle.Of(item, model.Units)
            : PlacedDrawing.Of(selected[0]) is { } drawing ? (drawing.Record.IsElevation ? [BlockMove.Of(drawing)] : [.. AreaCorners.Of(drawing), .. BlockMove.Of(drawing, drawing.Record.Size(model.Units.Scale) is not null)])
            : PlacedTable.Of(selected[0]) is { } table ? [new Handle(table.Block.Id, HandleKind.TableCorner, table.Corner, Vector3d.Zero)] : [];
    }

    /// <summary>Whether a view looks straight down or up, where an arrow that moves something up or down has no meaning.</summary>
    private static bool LooksAlongZ(RhinoViewport viewport) => viewport.CameraDirection.IsParallelTo(Vector3d.ZAxis, 1e-3) != 0;

    /// <summary>The same for one view. An object that is wholly hidden there has none. A beam above the cut of a plan shows as a line.</summary>
    public static Handle[] Shown(RhinoDoc? doc, RhinoViewport viewport) =>
        [.. Shown(doc)
            .Where(h => !(LooksAlongZ(viewport) && !h.Direction.IsZero && h.Direction.IsParallelTo(Vector3d.ZAxis, 1e-3) != 0))
            .Where(h => doc!.Objects.FindId(h.Id) is { } item && (SeenSpace.Shows(item, viewport) || Lines.HasAbove(doc, viewport, item.Id)))];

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
        if (e.MouseButton == MouseButton.Left && e.ShiftKeyDown && !e.IsCtrlDown() && !Command.InCommand() && e.View?.Document is { } shiftDoc
            && IsShowingAll(shiftDoc) && Hit(shiftDoc, e.View.ActiveViewport, e.ViewportPoint) is { Direction.IsZero: true } point)
        {
            // Shift picks points to move together.
            e.Cancel = true;
            TogglePicked(point);
            shiftDoc.Views.Redraw();
            return;
        }
        if (e.MouseButton != MouseButton.Left || e.ShiftKeyDown || e.IsCtrlDown() || Command.InCommand()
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
    internal sealed class Drawing : DisplayConduit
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
                    bool isPicked = Picked.Contains((handle.Id, handle.Name));
                    e.Display.DrawPoint(handle.Place, PointStyle.RoundControlPoint, isPicked ? 8 : 5, isPicked ? Color.Orange : color);
                }
                else
                {
                    DrawArrow(e.Display, line, color);
                }
            }
            DrawGuidePlanes(e, color);
        }

        /// <summary>The four corners of the upright plane of a guide, from its bottom to its top along its line.</summary>
        internal static Point3d[]? Plane(DocumentModel model, Guid id)
        {
            if (model.Get(id)?.GuideHandles is not { } g)
            {
                return null;
            }
            Point3d At(double[] along, double[] height) => model.Units.Point([along[0], along[1], height[2]]);
            return [At(g.Start, g.Bottom), At(g.End, g.Bottom), At(g.End, g.Top), At(g.Start, g.Top)];
        }

        /// <summary>The upright plane of a guide whose points show: from its bottom to its top, along its line. A curved guide shows its chord.</summary>
        private static void DrawGuidePlanes(DrawEventArgs e, Color color)
        {
            if (e.RhinoDoc is not { } doc || Models.Find(doc) is not { } model)
            {
                return;
            }
            foreach (Guid id in Shown(doc, e.Viewport).Where(h => h.Kind == HandleKind.GuideTop).Select(h => h.Id).Distinct())
            {
                if (Plane(model, id) is { } corners)
                {
                    e.Display.DrawDottedPolyline(corners, color, true);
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