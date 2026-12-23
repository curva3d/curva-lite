using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Places what goes in a wall: in a wall when one is near, or standing free.</summary>
public abstract class PlaceInWallCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <summary>The other ways of making it, which end the question for a point.</summary>
    private string[] Ways => Kind == ObjectKind.Window ? [MakingWay.FromCurves] : [];

    /// <inheritdoc/>
    public override string EnglishName => Kind.ToString();

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, Kind, mode);
            ask.InWays(way =>
            {
                if (way == MakingWay.FromCurves)
                {
                    while (new HolesFromCurves(ask, Kind).Run())
                    {
                    }
                    return null;
                }
                string? option = null;
                while (Place(ask, ref option) is { } made)
                {
                    ask.Make(made);
                }
                return option;
            });
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>Ask for everything one object needs. Nothing when the user is finished.</summary>
    private JsonObject? Place(ObjectPrompt ask, ref string? option)
    {
        DocumentModel model = ask.Model;
        JsonObject settings = ask.Settings;
        Units units = model.Units;
        Guid id = Guid.NewGuid();
        // The view where the place is given decides which walls count.
        SeenWalls seen = SeenWalls.All;
        JsonObject Made(Point3d at, double[]? direction = null, double[]? towards = null) =>
            Edits.AddDoor(Kind, id, units.Metres(at), direction, towards, settings, seen);
        bool IsInWall(Point3d to) => model.Core.FindWall(units.Metres(to), settings, seen) is not null
            || model.Core.InCurtainWall(units.Metres(to), settings);
        string name = EnglishName.ToLowerInvariant();
        // A free one stands on the construction plane. In a wall, its height is measured from the wall.
        Point3d Standing(Point3d to, double level)
        {
            seen = SeenSpace.Walls(model.Doc);
            return IsInWall(to) ? to : new Point3d(to.X, to.Y, level);
        }
        PointAnswer first = ask.Ask($"Place of {name}", null, false, (preview, to, level) => preview.Show(Made(Standing(to, level))), MakingWay.FromCurves);
        if (first.At is not { } picked)
        {
            option = first.Option;
            return null;
        }
        Point3d place = Standing(picked, first.Level);
        double[]? direction = null;
        if (!IsInWall(place))
        {
            double[] Way(Point3d to) => [to.X - place.X, to.Y - place.Y];
            if (ask.Ask($"Direction of {name}", place, true, (preview, to, _) => preview.Show(Made(place, Way(to)))).At is not { } way)
            {
                return null;
            }
            direction = Way(way);
        }
        if (Kind == ObjectKind.Opening)
        {
            return Made(place, direction);
        }
        JsonObject Opening(Point3d to) => Made(place, direction, units.Metres(to));
        return ask.Ask("Side it opens to", place, true, (preview, to, _) => preview.Show(Opening(to))).At is { } side ? Opening(side) : null;
    }
}
