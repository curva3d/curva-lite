using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// The FromCurves option of <c>Window</c>: one window for each closed curve with straight sides that the user picks. The curve gives
/// its shape, its size and its height; it goes into a wall that is near it, and stands free otherwise. The curves stay as they are.
/// </summary>
internal sealed class WindowsFromCurves(ObjectPrompt ask, ObjectKind kind)
{
    private readonly DocumentModel model = ask.Model;
    private readonly List<JsonObject> made = [];
    private readonly Skipped skipped = new();

    /// <summary>Make windows from curves, again and again until the user gives none.</summary>
    /// <exception cref="CoreException">They could not be made.</exception>
    public void RunUntilDone()
    {
        while (Run())
        {
        }
    }

    private bool Run()
    {
        Curve[] curves =
        [
            .. CurvePicking.Pick(model.Doc, $"Select closed curves for {kind.Key()}s", ObjectType.Curve, ask.Before, ask.Form, ask.Preview, ShowSelected)
                .OfType<Curve>(),
        ];
        if (curves.Length == 0)
        {
            return false;
        }
        Read(curves);
        if (made.Count > 0)
        {
            model.Edit([.. made]);
        }
        if (skipped.Message() is { } message)
        {
            RhinoApp.WriteLine(message);
        }
        model.Doc.Views.Redraw();
        return true;
    }

    internal void ShowSelected()
    {
        Read(CurvePicking.Selected(model.Doc).OfType<Curve>());
        ask.Preview.Show(made);
        model.Doc.Views.Redraw();
    }

    private void Read(IEnumerable<Curve> curves)
    {
        made.Clear();
        skipped.Clear();
        SeenWalls seen = SeenSpace.Walls(model.Doc);
        foreach (Curve curve in curves)
        {
            if (!curve.IsClosed)
            {
                skipped.Add("curve that is not closed", "curves that are not closed");
                continue;
            }
            // OPO's outline has straight sides only, so a curve with arcs waits for it.
            if (!curve.TryGetPolyline(out Polyline line))
            {
                skipped.Add("curve with arcs, as the outline of a window has straight sides", "curves with arcs, as the outline of a window has straight sides");
                continue;
            }
            JsonObject edit = ShapeEdits.AddFromCurve(kind, Guid.NewGuid(), line.Select(p => model.Units.Metres(p)), ask.Settings, seen);
            try
            {
                model.Core.Preview([edit]);
                made.Add(edit);
            }
            catch (CoreException e)
            {
                string why = e.Message.TrimEnd('.');
                skipped.Add($"curve ({why})", $"curves ({why})");
            }
        }
    }
}
