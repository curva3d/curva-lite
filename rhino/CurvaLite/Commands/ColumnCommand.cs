using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Places columns: a click for the point, and one to turn it.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a21")]
public sealed class ColumnCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Column";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, ObjectKind.Column, mode);
            while (Place(ask) is { } made)
            {
                ask.Make(made);
            }
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>Ask for everything one column needs. Nothing when the user is finished.</summary>
    private static JsonObject? Place(ObjectPrompt ask)
    {
        Guid id = Guid.NewGuid();
        Units units = ask.Model.Units;
        // It stands on the construction plane, whatever the point was snapped to.
        JsonObject At(Point3d to, double level, double turn)
        {
            JsonObject settings = ask.Settings.DeepClone().AsObject();
            settings["rotation"] = settings["rotation"]!.GetValue<double>() + turn;
            return Edits.AddMember(ObjectKind.Column, id, units.Metres(new Point3d(to.X, to.Y, level)), null, settings);
        }
        PointAnswer first = ask.Ask("Place of column", null, false, (preview, to, level) => preview.Show(At(to, level, 0)));
        if (first.At is not { } place)
        {
            return null;
        }
        Point3d foot = new(place.X, place.Y, first.Level);
        PointAnswer way = ask.Ask(
            "Direction of column. Press Enter to leave it straight", foot, true, (preview, to, _) => preview.Show(At(foot, foot.Z, Angle(to - foot))));
        return way.IsCancelled ? null : At(foot, foot.Z, way.At is { } towards ? Angle(towards - foot) : 0);
    }

    /// <summary>The angle of a direction in plan, in degrees, without the rounding of a right angle.</summary>
    private static double Angle(Vector3d way) => Math.Round(Math.Atan2(way.Y, way.X) * 180 / Math.PI, 9);
}
