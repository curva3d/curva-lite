using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.UI;

/// <summary>What an object with some settings looks like, or why it cannot be made.</summary>
/// <param name="Lines">Its lines. Details are the thinner ones.</param>
/// <param name="Refusal">Why it cannot be made, or null when it can.</param>
internal sealed record Looks((Line[] Lines, bool IsDetail)[] Lines, string? Refusal);

/// <summary>
/// The lines of an object with some settings, to show in a window. The core makes them, as for the live preview, but
/// without the objects of the model, so that a large one is as fast.
/// </summary>
internal static class Example
{
    /// <summary>What an object with these settings looks like. It is never added to the model.</summary>
    /// <param name="first">Changes to make before, such as those to the styles that are only shown yet.</param>
    public static Looks Of(RhinoDoc doc, ObjectKind kind, JsonObject settings, IReadOnlyCollection<JsonObject>? first = null)
    {
        try
        {
            return new Looks(Lines(doc, kind, settings, first), null);
        }
        catch (CoreException e)
        {
            return new Looks([], e.Message);
        }
    }

    private static (Line[] Lines, bool IsDetail)[] Lines(RhinoDoc doc, ObjectKind kind, JsonObject settings, IReadOnlyCollection<JsonObject>? first)
    {
        if (kind == ObjectKind.Table)
        {
            return [(Table(doc, settings, first), false)];
        }
        Guid id = Guid.NewGuid();
        Units units = Units.Of(doc);
        JsonObject[] edits = Edit(doc, id, kind, settings);
        Preview preview = Models.For(doc).Core.Example([.. first ?? [], .. edits]);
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
    private static Line[] Table(RhinoDoc doc, JsonObject settings, IReadOnlyCollection<JsonObject>? first)
    {
        TableContent content = Models.For(doc).Core.NewTable(new JsonObject { ["style"] = settings["style"]!.DeepClone(), ["dynamic"] = true }, [], first);
        return TableBlocks.Shown(doc, content, TableBlocks.Millimetre(doc, false, settings["scale"]?.GetValue<double>() ?? 1)).Lines;
    }

    private static Line[] Pieces(IEnumerable<Point3d[]> lines) =>
        [.. lines.SelectMany(points => points.Zip(points.Skip(1), (a, b) => new Line(a, b)))];

    /// <summary>An object of a usual size.</summary>
    private static JsonObject[] Edit(RhinoDoc doc, Guid id, ObjectKind kind, JsonObject settings)
    {
        double[] start = [0, 0, 0];
        double[] At(double x, double y, double z = 0) => [x, y, z];
        LevelList levels = LevelStore.Of(doc).List;
        switch (kind)
        {
            case ObjectKind.Wall or ObjectKind.CurtainWall:
                return [Edits.AddWall(id, start, At(3, 0), settings, kind)];
            case ObjectKind.Slab:
                return [Edits.AddSlab(id, Edits.Rectangle(start, At(4, 3), [1, 0]), settings)];
            case ObjectKind.Roof:
                return [Edits.AddRoof(id, Edits.Rectangle(start, At(5, 4), [1, 0]), settings)];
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
            case ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation:
                return [FurnitureEdits.Add(kind, id, start, settings)];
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
