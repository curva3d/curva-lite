using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Fills rooms that the user clicks in with spaces, or makes spaces from closed curves or level surfaces.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a30")]
public sealed class SpaceCommand : Command
{
    /// <summary>What to say about a space that has no outline.</summary>
    internal const string NotClosed = "Nothing closes off this room on all sides, so the space has no hatch and its area is 0.";

    /// <inheritdoc/>
    public override string EnglishName => "Space";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Space, mode);
        ask.InWays(way =>
        {
            if (way == MakingWay.First)
            {
                return InRooms(ask);
            }
            new ObjectsFromAreas(ask, ObjectKind.Space, way == MakingWay.FromSurfaces).RunUntilDone();
            return null;
        });
        return Result.Success;
    });

    /// <summary>Fill one room after the other.</summary>
    /// <returns>The way to go on in, or null when the user is done.</returns>
    private static string? InRooms(ObjectPrompt ask)
    {
        Units units = ask.Model.Units;
        while (true)
        {
            Guid id = Guid.NewGuid();
            JsonObject In(Point3d at, double level) => SpaceEdits.Add(
                id, SpaceEdits.Room(units.Metres(at)), level / units.Scale, SpatialElements.Around(ask.Model.Doc), ask.Settings);
            PointAnswer answer = ask.Ask("Point in a room", null, false, (preview, to, level) => preview.Show(In(to, level)), MakingWay.FromCurves, MakingWay.FromSurfaces);
            if (answer.At is not { } point)
            {
                return answer.Option;
            }
            if (ask.Make(In(point, answer.Level)) && ask.Model.Get(id) is { Space.Rings.Length: 0 })
            {
                RhinoApp.WriteLine(NotClosed);
            }
        }
    }
}
