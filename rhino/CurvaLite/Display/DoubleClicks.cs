using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Input.Custom;
using Rhino.UI;
using Command = Rhino.Commands.Command;
using Forms = Eto.Forms;

namespace CurvaLite.Display;

/// <summary>
/// A double-click on an object of Curva Lite shows its properties, and with Alt, Shift or Ctrl its style. Rhino's own answer to
/// it, editing the block, would break the object.
/// </summary>
internal sealed class DoubleClicks : MouseCallback
{
    /// <inheritdoc/>
    protected override void OnMouseDoubleClick(MouseCallbackEventArgs e) => Guard.Run(() => Answer(e));

    private static void Answer(MouseCallbackEventArgs e)
    {
        if (e.MouseButton != MouseButton.Left || Command.InCommand() || e.View is not { Document: { } doc } view
            || Find(doc, view, e.ViewportPoint) is not { } item)
        {
            return;
        }
        e.Cancel = true;
        bool isStyle = e.ShiftKeyDown || e.IsCtrlDown() || Forms.Keyboard.Modifiers.HasFlag(Forms.Keys.Alt);
        Forms.Application.Instance.AsyncInvoke(() => Guard.Run(() => Show(doc, item, isStyle)));
    }

    private static void Show(RhinoDoc doc, Guid item, bool isStyle)
    {
        if (Command.InCommand())
        {
            return;
        }
        // With Shift or Ctrl the first press can have added or taken away something.
        doc.Objects.UnselectAll();
        doc.Objects.Select(item);
        doc.Views.Redraw();
        RhinoApp.RunScript(doc.RuntimeSerialNumber, isStyle ? "_StyleProperties" : "_ObjectProperties", false);
    }

    /// <summary>The object of Curva Lite at a pixel, when that is what Rhino finds there first.</summary>
    private static Guid? Find(RhinoDoc doc, RhinoView view, System.Drawing.Point at)
    {
        if (Models.Find(doc) is not { } model)
        {
            return null;
        }
        using PickContext pick = new()
        {
            View = view,
            PickStyle = PickStyle.PointPick,
            PickMode = view.ActiveViewport.DisplayMode.DisplayAttributes.ShadingEnabled ? PickMode.Shaded : PickMode.Wireframe,
        };
        pick.SetPickTransform(view.ActiveViewport.GetPickTransform(at));
        view.ActiveViewport.GetFrustumLine(at.X, at.Y, out Rhino.Geometry.Line line);
        pick.PickLine = line;
        pick.UpdateClippingPlanes();
        RhinoObject[] found = [.. (doc.Objects.PickObjects(pick) ?? []).Select(p => p.Object()).OfType<RhinoObject>()];
        // The first press selected the one that the user means, also where several are in the same place. What is selected
        // is not found again.
        RhinoObject? item = doc.Objects.GetSelectedObjects(false, false).FirstOrDefault(o => pick.PickFrustumTest(o.Geometry.GetBoundingBox(true), out _))
            ?? found.FirstOrDefault();
        return item is not null && Ours.Of(model, item) is { } ours ? ours.Id : null;
    }
}
