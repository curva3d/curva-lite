using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>The changes of section lines that have jogs and styles. Places are in metres.</summary>
internal static class SectionEdits
{
    /// <summary>Draw a section line through points. The first and the last are its ends, the others its jogs.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="points">Two or more points.</param>
    /// <param name="towards">A point on the side to look to, or null while that is not known.</param>
    /// <param name="settings">Its settings.</param>
    /// <param name="style">Its style, whole, or null for the first style that every file starts with.</param>
    public static JsonObject Add(Guid id, IReadOnlyList<double[]> points, double[]? towards, JsonObject settings, JsonNode? style)
    {
        JsonObject edit = Edits.AddSection(id, points[0], points[^1], towards, settings);
        edit["jogs"] = Edits.Flats(points.Skip(1).Take(points.Count - 2));
        if (style is not null)
        {
            edit["style"] = style.DeepClone();
        }
        return edit;
    }

    /// <summary>A jog at the place of the line that is nearest to a point.</summary>
    public static JsonObject AddJog(Guid id, double[] near) => Edits.Make("add_section_jog", id, ("near", Edits.Flat(near)));

    /// <summary>Take away the jog that is nearest to a point.</summary>
    public static JsonObject RemoveJog(Guid id, double[] near) => Edits.Make("remove_section_jog", id, ("near", Edits.Flat(near)));

    /// <summary>Drag a jog, counted from the start.</summary>
    public static JsonObject MoveJog(Guid id, int index, double[] to) =>
        Edits.Make("move_section_jog", id, ("index", index), ("to", Edits.Flat(to)));

    /// <summary>Drag the text at an end: <c>start</c> or <c>end</c>.</summary>
    public static JsonObject MoveText(Guid id, string end, double[] to) =>
        Edits.Make("move_section_text", id, ("end", end), ("to", Edits.Flat(to)));

    /// <summary>Give section lines a style, whole.</summary>
    public static JsonObject SetStyle(IEnumerable<Guid> ids, JsonNode style) =>
        new() { ["do"] = "set_section_style", ["ids"] = Edits.Ids(ids), ["style"] = style.DeepClone() };
}
