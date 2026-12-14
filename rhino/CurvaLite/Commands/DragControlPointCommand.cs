using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Drags a control point of the selected wall or door. The mouse starts it; it can also be typed or
/// scripted. As a command it has snaps, Ortho, typed input and one undo step.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a03")]
[CommandStyle(Style.Hidden)]
public sealed class DragControlPointCommand : Command
{
    private static Handle? pressed;

    /// <inheritdoc/>
    public override string EnglishName => "DragWallDoorPoint";

    /// <summary>Start a drag with the mouse button down.</summary>
    internal static void Start(RhinoDoc doc, Handle handle)
    {
        pressed = handle;
        // Rhino has to finish with the mouse button first.
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(doc.RuntimeSerialNumber, "_DragWallDoorPoint", false));
    }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        (Handle? handle, bool isMouseDown) = (pressed, pressed is not null);
        pressed = null;
        handle ??= Choose(doc);
        if (handle is null || Models.Find(doc) is not { } model)
        {
            return Result.Nothing;
        }
        // There is nothing to choose for turning around.
        Point3d? chosen = handle.Kind == HandleKind.SectionTurn ? handle.Place : Ask(model, handle, isMouseDown);
        if (chosen is not { } to)
        {
            return Result.Cancel;
        }
        try
        {
            model.Edit(handle.Edit(model.Units.Metres(to), SeenSpace.Walls(model.Doc)));
            doc.Views.Redraw();
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    private static Handle? Choose(RhinoDoc doc)
    {
        Handle[] shown = Handles.Shown(doc);
        if (shown.Length == 0)
        {
            RhinoApp.WriteLine("Select one wall, door, opening or section line first.");
            return null;
        }
        if (doc.Views.ActiveView is { } view && Handles.Shown(doc, view.ActiveViewport).Length == 0)
        {
            RhinoApp.WriteLine("This view hides the selected object. Use another view to change it.");
            return null;
        }
        using GetOption get = new();
        get.SetCommandPrompt("Control point");
        foreach (Handle handle in shown)
        {
            get.AddOption(handle.Kind.ToString());
        }
        return get.Get() == GetResult.Option ? shown[get.OptionIndex() - 1] : null;
    }

    private static Point3d? Ask(DocumentModel model, Handle handle, bool isMouseDown)
    {
        using PreviewConduit preview = new(model.Doc);
        Tracked? before = model.Get(handle.Id);
        using PreviewGetPoint get = new("New place", preview, (conduit, to, _) => Show(conduit, model, handle, before, to));
        get.SetBasePoint(handle.Place, true);
        Constrain(get, handle);
        if (get.Get(isMouseDown) == GetResult.Point)
        {
            // A click without a drag picks the point up: the next click puts it down.
            if (!isMouseDown || get.Point().DistanceTo(handle.Place) > model.Doc.ModelAbsoluteTolerance)
            {
                return get.Point();
            }
            if (get.Get() == GetResult.Point)
            {
                return get.Point();
            }
        }
        return null;
    }

    /// <summary>Keep the cursor on what the control point can change.</summary>
    private static void Constrain(GetPoint get, Handle handle)
    {
        if (handle.Direction.IsZero)
        {
            get.Constrain(new Plane(handle.Place, Vector3d.ZAxis), false);
        }
        else
        {
            get.Constrain(new Line(handle.Place, handle.Direction));
        }
    }

    private static void Show(PreviewConduit conduit, DocumentModel model, Handle handle, Tracked? before, Point3d to)
    {
        conduit.Show(handle.Edit(model.Units.Metres(to), SeenSpace.Walls(model.Doc)), handle.Id);
        if (handle.Kind == HandleKind.TopArrow && before?.WallHandles is { } wall)
        {
            conduit.Measure(model.Units.Point(wall.Bottom), to);
        }
        else if (handle.Kind == HandleKind.BottomArrow)
        {
            conduit.Measure(handle.Place, to);
        }
    }
}