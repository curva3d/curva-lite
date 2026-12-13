using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Commands;

/// <summary>Places doors: in a wall when one is near, or standing free.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a02")]
public sealed class DoorCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Door";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        JsonObject settings = SettingField.Starting(ObjectKind.Door);
        DocumentModel model;
        try
        {
            model = Models.For(doc);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
        using SettingsForm? form = SettingsForm.Open(doc, ObjectKind.Door, settings, mode == RunMode.Interactive);
        using PreviewConduit preview = new(doc);
        while (Place(model, settings, form, preview) is { } door)
        {
            try
            {
                model.Edit(door);
                doc.Views.Redraw();
            }
            catch (CoreException e)
            {
                RhinoApp.WriteLine(e.Message);
            }
        }
        return Result.Success;
    }

    /// <summary>Ask for everything one door needs. Nothing when the user is finished.</summary>
    private static JsonObject? Place(DocumentModel model, JsonObject settings, SettingsForm? form, PreviewConduit preview)
    {
        Units units = model.Units;
        Guid id = Guid.NewGuid();
        JsonObject Door(Point3d at, double[]? direction = null, double[]? towards = null) =>
            Edits.AddDoor(id, units.Metres(at), direction, towards, settings);
        bool IsInWall(Point3d to) => model.Core.FindWall(units.Metres(to), settings) is not null;
        // A free door stands on the construction plane. In a wall, its height is measured from the wall.
        Point3d Standing(Point3d to, double level) => IsInWall(to) ? to : new Point3d(to.X, to.Y, level);
        Point3d? at = Ask("Place of door", null, Standing, to => Door(to), settings, form, preview, model.Doc);
        if (at is not { } place)
        {
            return null;
        }
        double[]? direction = null;
        if (!IsInWall(place))
        {
            double[] Way(Point3d to) => [to.X - place.X, to.Y - place.Y];
            at = Ask("Direction of door", place, Picked, to => Door(place, Way(to)), settings, form, preview, model.Doc);
            if (at is not { } way)
            {
                return null;
            }
            direction = Way(way);
        }
        at = Ask("Side it opens to", place, Picked, to => Door(place, direction, units.Metres(to)), settings, form, preview, model.Doc);
        return at is { } side ? Door(place, direction, units.Metres(side)) : null;
    }

    private static Point3d Picked(Point3d to, double level) => to;

    /// <param name="prompt">What to ask.</param>
    /// <param name="from">Where the door is, if that is known.</param>
    /// <param name="place">Which point is meant, from the picked one and the height of its construction plane.</param>
    /// <param name="door">The door for a point.</param>
    private static Point3d? Ask(
        string prompt, Point3d? from, Func<Point3d, double, Point3d> place, Func<Point3d, JsonObject> door,
        JsonObject settings, SettingsForm? form, PreviewConduit preview, RhinoDoc doc)
    {
        while (true)
        {
            using PreviewGetPoint get = new(prompt, preview, (conduit, to, level) => conduit.Show(door(place(to, level))));
            get.AcceptNothing(true);
            Dictionary<int, SettingField> options = get.AddSettings(ObjectKind.Door, settings, doc);
            if (from is { } start)
            {
                get.SetBasePoint(start, true);
                get.DrawLineFromPoint(start, true);
            }
            GetResult result = get.Get();
            preview.Clear();
            switch (result)
            {
                case GetResult.Point:
                    return place(get.Point(), get.PlaneHeight(doc));
                case GetResult.Option:
                    SettingPrompt.Ask(options[get.OptionIndex()], settings, doc);
                    form?.Refresh();
                    continue;
                default:
                    return null;
            }
        }
    }
}