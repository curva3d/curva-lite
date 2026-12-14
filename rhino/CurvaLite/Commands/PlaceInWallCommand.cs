using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Commands;

/// <summary>Places what goes in a wall: in a wall when one is near, or standing free.</summary>
public abstract class PlaceInWallCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <inheritdoc/>
    public override string EnglishName => Kind.ToString();

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        JsonObject settings = SettingField.Starting(Kind);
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
        using SettingsForm? form = SettingsForm.Open(doc, Kind, settings, mode == RunMode.Interactive);
        using PreviewConduit preview = new(doc);
        while (Place(model, settings, form, preview) is { } made)
        {
            try
            {
                model.Edit(made);
                doc.Views.Redraw();
            }
            catch (CoreException e)
            {
                RhinoApp.WriteLine(e.Message);
            }
        }
        return Result.Success;
    }

    /// <summary>Ask for everything one object needs. Nothing when the user is finished.</summary>
    private JsonObject? Place(DocumentModel model, JsonObject settings, SettingsForm? form, PreviewConduit preview)
    {
        Units units = model.Units;
        Guid id = Guid.NewGuid();
        // The view where the place is given decides which walls count.
        SeenWalls seen = SeenWalls.All;
        JsonObject Made(Point3d at, double[]? direction = null, double[]? towards = null) =>
            Edits.AddDoor(Kind, id, units.Metres(at), direction, towards, settings, seen);
        bool IsInWall(Point3d to) => model.Core.FindWall(units.Metres(to), settings, seen) is not null;
        string name = EnglishName.ToLowerInvariant();
        // A free door or opening stands on the construction plane. In a wall, its height is measured from the wall.
        Point3d Standing(Point3d to, double level)
        {
            seen = SeenSpace.Walls(model.Doc);
            return IsInWall(to) ? to : new Point3d(to.X, to.Y, level);
        }
        Point3d? at = Ask($"Place of {name}", null, Standing, to => Made(to), settings, form, preview, model.Doc);
        if (at is not { } place)
        {
            return null;
        }
        double[]? direction = null;
        if (!IsInWall(place))
        {
            double[] Way(Point3d to) => [to.X - place.X, to.Y - place.Y];
            at = Ask($"Direction of {name}", place, Picked, to => Made(place, Way(to)), settings, form, preview, model.Doc);
            if (at is not { } way)
            {
                return null;
            }
            direction = Way(way);
        }
        if (Kind == ObjectKind.Opening)
        {
            return Made(place, direction);
        }
        at = Ask("Side it opens to", place, Picked, to => Made(place, direction, units.Metres(to)), settings, form, preview, model.Doc);
        return at is { } side ? Made(place, direction, units.Metres(side)) : null;
    }

    private static Point3d Picked(Point3d to, double level) => to;

    /// <param name="prompt">What to ask.</param>
    /// <param name="from">Where the object is, if that is known.</param>
    /// <param name="place">Which point is meant, from the picked one and the height of its construction plane.</param>
    /// <param name="made">The object for a point.</param>
    private Point3d? Ask(
        string prompt, Point3d? from, Func<Point3d, double, Point3d> place, Func<Point3d, JsonObject> made,
        JsonObject settings, SettingsForm? form, PreviewConduit preview, RhinoDoc doc)
    {
        while (true)
        {
            using PreviewGetPoint get = new(prompt, preview, (conduit, to, level) => conduit.Show(made(place(to, level))));
            get.AcceptNothing(true);
            Dictionary<int, SettingField> options = get.AddSettings(Kind, settings, doc);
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