using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.UI;

/// <summary>The lines of an object with some settings, to show in a window. The core makes them, as for the live preview.</summary>
internal static class Example
{
    /// <summary>
    /// Where the example stands, in metres: so far away that no object of the model joins it. It is never added to the model.
    /// </summary>
    private const double Away = -50000;

    /// <summary>What the object looks like. Details are the thinner lines.</summary>
    /// <exception cref="CoreException">It cannot be made with these settings.</exception>
    public static (Line[] Lines, bool IsDetail)[] Of(RhinoDoc doc, ObjectKind kind, JsonObject settings)
    {
        if (kind == ObjectKind.Table)
        {
            return [(Table(doc, settings), false)];
        }
        Guid id = Guid.NewGuid();
        Units units = Units.Of(doc);
        Preview preview = Models.For(doc).Core.Preview(Edit(doc, id, kind, settings));
        return
        [
            .. preview.Objects.Where(o => o.Id == id).SelectMany(o =>
            {
                Transform place = units.Place(o.Frame);
                return new[] { (Pieces(units.Lines(place, o.Lines)), false), (Pieces(units.Lines(place, o.Details)), true) };
            }),
        ];
    }

    /// <summary>The cells of a table that lists everything.</summary>
    private static Line[] Table(RhinoDoc doc, JsonObject settings)
    {
        TableContent content = Models.For(doc).Core.NewTable(new JsonObject { ["style"] = settings["style"]!.DeepClone(), ["dynamic"] = true }, []);
        return TableBlocks.Outline(doc, content, TableBlocks.Millimetre(doc, false, settings["scale"]!.GetValue<double>()));
    }

    private static Line[] Pieces(IEnumerable<Point3d[]> lines) =>
        [.. lines.SelectMany(points => points.Zip(points.Skip(1), (a, b) => new Line(a, b)))];

    /// <summary>An object of a usual size.</summary>
    private static JsonObject[] Edit(RhinoDoc doc, Guid id, ObjectKind kind, JsonObject settings)
    {
        double[] start = [Away, Away, 0];
        double[] At(double x, double y, double z = 0) => [Away + x, Away + y, z];
        LevelList levels = LevelStore.Of(doc).List;
        switch (kind)
        {
            case ObjectKind.Wall or ObjectKind.CurtainWall:
                return [Edits.AddWall(id, start, At(3, 0), settings, kind)];
            case ObjectKind.Slab:
                return [Edits.AddSlab(id, Edits.Rectangle(start, At(4, 3), [1, 0]), settings)];
            case ObjectKind.Column:
                return [Edits.AddMember(kind, id, start, null, settings)];
            case ObjectKind.Beam:
                return [Edits.AddMember(kind, id, start, At(3, 0), settings)];
            case ObjectKind.Stair:
                return [Edits.AddStair(id, start, [], At(1, 0), levels, settings)];
            case ObjectKind.Railing:
                return [Edits.AddRailing(id, [start, At(3, 0)], settings)];
            case ObjectKind.Space:
                JsonObject floor = Edits.Area([[start, At(4, 0), At(4, 3), At(0, 3)]]);
                return [SpaceEdits.Add(id, SpaceEdits.Outline(floor), 0, new Surroundings(levels, []), settings)];
            case ObjectKind.Guide:
                return [GuideEdits.Add(id, start, At(4, 0), levels, GuideCommand.Placed(settings, 0, Units.Of(doc)))];
            case ObjectKind.Section:
                return [Edits.AddSection(id, start, At(4, 0), At(2, 2), settings)];
            case ObjectKind.Tag:
                Guid wall = Guid.NewGuid();
                return
                [
                    Edits.AddWall(wall, start, At(3, 0), SettingField.Starting(ObjectKind.Wall)),
                    TagEdits.Add(id, wall, At(1.5, 1), levels, settings),
                ];
            default:
                return [Edits.AddDoor(kind, id, start, [1, 0], kind == ObjectKind.Opening ? null : At(0, 1), settings)];
        }
    }
}
