using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>One open model in the core. All values are in metres and degrees.</summary>
internal sealed class CoreSession : IDisposable
{
    /// <summary>How the core names things.</summary>
    internal static readonly JsonSerializerOptions Names = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private static readonly Lazy<JsonElement> StartingValues =
        new(() => NativeCore.Call(new JsonObject { ["do"] = "defaults" }));

    private readonly long session = NativeCore.Call(new JsonObject
    {
        ["do"] = "open",
        ["objects"] = Path.Combine(NativeCore.Folder, "opo"),
    }).GetInt64();

    /// <summary>The starting settings of each kind of object, and the styles of a new file.</summary>
    public static JsonElement Defaults => StartingValues.Value;

    public Changes Apply(IEnumerable<JsonObject> edits) => Read<Changes>("apply", ("edits", List(edits)));

    public Preview Preview(IEnumerable<JsonObject> edits) => Read<Preview>("preview", ("edits", List(edits)));

    /// <param name="records">All objects of the file.</param>
    /// <param name="styles">Its styles, by their name in the core.</param>
    public Changes Load(IReadOnlyCollection<ObjectRecord> records, (string Name, JsonNode? Styles)[] styles)
    {
        JsonObject file = [];
        foreach ((string name, JsonNode? all) in Edits.ByKind(records).Concat(styles))
        {
            file[name] = all;
        }
        return Read<Changes>("load", ("file", file));
    }

    /// <summary>Write the numbers in labels another way. It answers the objects that this changes.</summary>
    public Changes SetFormat(NumberFormat format) => Read<Changes>("format", ("format", Edits.Json(format)));

    /// <summary>Objects with their full shapes, as if they were new.</summary>
    public Changes Shapes(IEnumerable<Guid> ids) => Read<Changes>("shapes", ("ids", Edits.Ids(ids)));

    /// <summary>The wall for a door at a point, of those that are seen.</summary>
    public Snap? FindWall(double[] point, JsonObject settings, SeenWalls seen) => Read<Snap?>("find_wall",
        ("point", Edits.Numbers(point)), ("settings", settings.DeepClone()), Edits.Heights(seen), Edits.Hidden(seen));

    /// <summary>What a floor plan shows besides the solids, cut at a height in metres.</summary>
    public CutLines[] CutLines(double z) => Read<CutLines[]>("cut_lines", ("z", z));

    /// <summary>The lines of the beams and stairs above a cut, in the model. Those that are wholly above <paramref name="top"/> are left out.</summary>
    public ObjectLines[] Overhead(double z, double? top) => Read<ObjectLines[]>("overhead", ("z", z), ("top", top));

    /// <summary>The profiles and materials for the styles of columns or beams.</summary>
    public ProfileChoices Profiles(ObjectKind kind) => Read<ProfileChoices>("profiles", ("of", kind.Key()));

    /// <summary>The materials for window styles.</summary>
    public WindowChoices WindowChoices() => Read<WindowChoices>("window_choices");

    /// <summary>What follows from the settings and the clicks of a stair that is being drawn.</summary>
    /// <param name="settings">Its settings. Without a height it goes up to the next level.</param>
    /// <param name="foot">Where it starts, at the height of the construction plane.</param>
    /// <param name="turns">The points that were clicked after it.</param>
    /// <param name="levels">The levels of the file.</param>
    public StairFacts StairFacts(JsonObject settings, double[] foot, IEnumerable<double[]> turns, LevelList levels) => Read<StairFacts>(
        "stair_facts", ("settings", settings.DeepClone()), ("start", Edits.Numbers(foot)), ("turns", Edits.Flats(turns)),
        ("levels", Edits.Json(levels)));

    /// <summary>Where walls or beams of the same style join.</summary>
    public Joint[] Joints() => Read<Joint[]>("joints");

    /// <summary>The section lines by reference, and the reference for a new one.</summary>
    public SectionList Sections() => Read<SectionList>("sections");

    /// <summary>The levels of a file, after a change when there is one.</summary>
    /// <param name="saved">The list in the file, or null when it has none.</param>
    /// <param name="edit">The change.</param>
    /// <param name="unit">How many of the file's units are in a metre.</param>
    /// <param name="written">The same for when a list was written that does not say it.</param>
    public static FileLevels Levels(JsonNode? saved, JsonObject? edit, double unit, double written) => NativeCore.Call(new JsonObject
    {
        ["do"] = "levels",
        ["saved"] = saved,
        ["edit"] = edit,
        ["unit"] = unit,
        ["written"] = written,
    }).Deserialize<FileLevels>(Names)!;

    /// <summary>What a view shows of the levels, after a change when there is one.</summary>
    public static SeenLevels LevelView(LevelList list, LevelView view, JsonObject? edit) => NativeCore.Call(new JsonObject
    {
        ["do"] = "level_view",
        ["saved"] = Edits.Json(list),
        // The lengths in a list that was read are right already.
        ["unit"] = list.Unit,
        ["written"] = list.Unit,
        ["view"] = Edits.Json(view),
        ["edit"] = edit,
    }).Deserialize<SeenLevels>(Names)!;

    /// <summary>A plan or section drawing after a change, how to make it, and whether it is up to date.</summary>
    /// <param name="levels">The levels of the file.</param>
    /// <param name="drawing">The saved drawing, or null for a new one.</param>
    /// <param name="factor">How many times larger another unit made it since it was saved.</param>
    /// <param name="edit">The change.</param>
    /// <param name="objects">All objects that can be drawn, to know what it shows.</param>
    /// <param name="make">Whether it is made from them now.</param>
    public DrawingPlan Drawing(
        LevelList levels, string? drawing, double factor, JsonObject? edit, DrawingObject[]? objects, bool make) => Read<DrawingPlan>(
        "drawing", ("saved", Edits.Json(levels)), ("unit", levels.Unit), ("written", levels.Unit),
        ("drawing", drawing is null ? null : JsonNode.Parse(drawing)), ("factor", factor), ("edit", edit?.DeepClone()),
        ("objects", objects is null ? null : Edits.Json(objects)), ("make", make));

    public void Dispose() => NativeCore.Call(new JsonObject { ["do"] = "close", ["session"] = session });

    private static JsonArray List(IEnumerable<JsonObject> edits) => new([.. edits.Select(e => e.DeepClone())]);

    private T Read<T>(string what, params (string Name, JsonNode? Value)[] fields)
    {
        JsonObject request = new() { ["do"] = what, ["session"] = session };
        foreach ((string name, JsonNode? value) in fields)
        {
            request[name] = value;
        }
        return NativeCore.Call(request).Deserialize<T>(Names)!;
    }
}