using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>One open model in the core. All values are in metres and degrees.</summary>
internal sealed partial class CoreSession : IDisposable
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

    /// <summary>Another number each time a join or cut that had run out of time has ended after all.</summary>
    public static long Late => NativeCore.Call(new JsonObject { ["do"] = "late" }).GetInt64();

    /// <summary>Make again what is shown without what was given up.</summary>
    public Changes TakeLate() => Read<Changes>("renew");

    /// <summary>What edits would change, with full shapes and looks, without making them.</summary>
    public Changes Trial(IEnumerable<JsonObject> edits) => Read<Changes>("trial", ("edits", List(edits)));

    public Preview Preview(IEnumerable<JsonObject> edits) => Read<Preview>("preview", ("edits", List(edits)));

    /// <summary>What objects look like that are made in a model with only the styles of this one.</summary>
    public Preview Example(IEnumerable<JsonObject> edits) => Read<Preview>("example", ("edits", List(edits)));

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

    /// <summary>Tell the layers of objects. It answers the texts that this changes.</summary>
    public Changes SetObjectLayers(JsonObject layers) => Read<Changes>("object_layers", ("layers", layers));

    /// <summary>Objects with their full shapes, as if they were new.</summary>
    public Changes Shapes(IEnumerable<Guid> ids) => Read<Changes>("shapes", ("ids", Edits.Ids(ids)));

    /// <summary>The corners of a roof's outline, in metres in the model. Edge n runs from corner n-1 to corner n, the last back to the first.</summary>
    public double[][] RoofOutline(Guid roof) => Read<double[][]>("roof_outline", ("id", roof.ToString()));

    /// <summary>The wall for a door at a point, of those that are seen.</summary>
    /// <summary>Whether a door at a point lies in a curtain wall.</summary>
    public bool InCurtainWall(double[] point, JsonObject settings) => Read<bool>("in_curtain_wall",
        ("point", Edits.Numbers(point)), ("settings", settings.DeepClone()));

    public Snap? FindWall(double[] point, JsonObject settings, SeenWalls seen) => Read<Snap?>("find_wall",
        ("point", Edits.Numbers(point)), ("settings", settings.DeepClone()), Edits.Heights(seen), Edits.Hidden(seen));

    /// <summary>What a floor plan shows besides the solids, cut at a height in metres.</summary>
    /// <param name="z">The height.</param>
    /// <param name="low">Where the level starts.</param>
    /// <param name="top">Where the next level starts.</param>
    public CutLines[] CutLines(double z, double? low = null, double? top = null) => Read<CutLines[]>("cut_lines", ("z", z), ("low", low), ("top", top));

    /// <summary>What a floor plan cuts at a height of its own, of the level between two heights.</summary>
    public OwnCut[] OwnCuts(double z, double low, double? top) => Read<OwnCut[]>("own_cuts", ("z", z), ("low", low), ("top", top));

    /// <summary>The lines between the layers of walls on an upright plane, in the model. Openings do not interrupt them.</summary>
    /// <param name="start">A point on the plane.</param>
    /// <param name="looks">The level direction across it.</param>
    public ObjectLines[] WallLayers(double[] start, double[] looks) =>
        Read<ObjectLines[]>("wall_layers", ("start", Edits.Flat(start)), ("looks", Edits.Numbers(looks)));

    /// <summary>The lines of the beams and stairs above a cut, in the model. Those that are wholly above <paramref name="top"/> are left out.</summary>
    public ObjectLines[] Overhead(double z, double? top) => Read<ObjectLines[]>("overhead", ("z", z), ("top", top));

    /// <summary>The profiles and materials for the styles of columns or beams.</summary>
    public ProfileChoices Profiles(ObjectKind kind) => Read<ProfileChoices>("profiles", ("of", kind.Key()));

    /// <summary>The column and row of the cell of a curtain wall that is nearest to a place, in metres. Null when it has none.</summary>
    public int[]? CurtainWallCell(Guid id, double[] at) => Read<int[]?>("curtain_wall_cell", ("id", id.ToString()), ("at", Edits.Numbers(at)));

    /// <summary>The outline of the hole that a stair needs, in metres: its free height above the steps and the slab above it.</summary>
    public Clearance StairClearance(Guid stair, double freeHeight, double slabThickness) =>
        Read<Clearance>("stair_clearance", ("id", stair.ToString()), ("free_height", freeHeight), ("slab_thickness", slabThickness));

    /// <summary>The steel sections by name that a column or a beam can have.</summary>
    public SteelSection[] SteelSections(ObjectKind kind) => Read<SteelSection[]>("steel_sections", ("of", kind.Key()));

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

    /// <summary>What a table shows now.</summary>
    /// <param name="id">The table.</param>
    /// <param name="view">What the core does not know: see <see cref="TableEdits.View"/>.</param>
    public TableContent Table(Guid id, JsonObject view) => Read<TableContent>("table", ("id", id.ToString()), ("view", view.DeepClone()));

    /// <summary>What a new table with these settings would show.</summary>
    /// <param name="edits">Changes to the styles that are only shown yet.</param>
    public TableContent NewTable(JsonObject settings, JsonObject view, IEnumerable<JsonObject>? edits = null) =>
        Read<TableContent>("table", ("settings", settings.DeepClone()), ("view", view.DeepClone()), ("edits", List(edits ?? [])));

    /// <summary>Write what a table shows now to a file: Excel for <c>.xlsx</c>, else CSV.</summary>
    /// <exception cref="CoreException">The file could not be written.</exception>
    public void ExportTable(Guid id, JsonObject view, string path, bool units, bool comma, bool areas = false, bool volumes = false, bool angles = false, bool semicolon = false) =>
        Read<JsonElement>(
            "table_export", ("id", id.ToString()), ("view", view.DeepClone()), ("path", path), ("units", units), ("areas", areas), ("volumes", volumes), ("angles", angles), ("comma", comma), ("semicolon", semicolon));

    /// <summary>Write the walls, doors and windows of one level to an IFC file.</summary>
    /// <param name="levels">The levels of the file.</param>
    /// <param name="options">The core's options: <c>project</c>, <c>level</c> and <c>only</c>.</param>
    /// <param name="path">The file.</param>
    /// <exception cref="CoreException">The file could not be written.</exception>
    internal IfcWritten ExportIfc(LevelList levels, JsonObject options, string path) => Read<IfcWritten>(
        "ifc_export", ("saved", Edits.Json(levels)), ("unit", levels.Unit), ("written", levels.Unit), ("options", options.DeepClone()), ("path", path));

    /// <summary>Where walls or beams of the same style join.</summary>
    public Joint[] Joints() => Read<Joint[]>("joints");

    /// <summary>The label for a new guide: the next free one after <paramref name="after"/>, or the first free of 1, 2, 3.</summary>
    public string GuideLabel(string? after) => Read<string>("guide_label", ("after", after));

    /// <summary>The guides that a view from aside shows, looking in a level direction, and only those behind a cut when it has one.</summary>
    public DrawnGuide[] SeenGuides(double[] looks, double[]? cut) =>
        Read<DrawnGuide[]>("seen_guides", ("looks", Edits.Flat(looks)), ("cut", cut is null ? null : Edits.Numbers(cut)));

    /// <summary>The plain Rhino objects that move with guides.</summary>
    /// <param name="guides">The guides that move.</param>
    /// <param name="objects">The objects that can.</param>
    /// <param name="free">Objects that were let go from their guides.</param>
    public Guid[] PlainOnGuides(IEnumerable<Guid> guides, IEnumerable<PlainObject> objects, IEnumerable<Guid> free) => Read<Guid[]>(
        "plain_on_guides", ("guides", Edits.Ids(guides)), ("objects", Edits.Json(objects.ToArray())), ("free", Edits.Ids(free)));

    /// <summary>The section lines by reference, and the reference for a new one.</summary>
    public SectionList Sections() => Read<SectionList>("sections");

    /// <summary>The own fields of the file, and of one object when <paramref name="id"/> is given, in the units of the file.</summary>
    /// <param name="id">The object, or null for the file only.</param>
    /// <param name="layer">The Rhino layer of the object.</param>
    /// <param name="unit">How many of the file's units are in a metre.</param>
    public FieldAnswer Fields(Guid? id, string layer, double unit) => Read<FieldAnswer>("fields",
        ("id", id is null ? null : JsonValue.Create(id.Value.ToString())),
        ("layer", JsonValue.Create(layer)),
        ("unit", JsonValue.Create(unit)));

    /// <summary>The fields that fit a plain Rhino object, with the values it shows. Its own values are in metres and so on.</summary>
    public FieldLine[] PlainFields(JsonObject own, string layer, double unit) => Read<FieldLine[]>("plain_fields",
        ("own", own.DeepClone()), ("layer", JsonValue.Create(layer)), ("unit", JsonValue.Create(unit)));

    /// <summary>What was typed for a field of a kind, as the value to save, or null when it was empty.</summary>
    public JsonNode? FieldValue(string kind, string text, double unit) => Read<JsonNode?>("field_value",
        ("kind", JsonValue.Create(kind)), ("text", JsonValue.Create(text)), ("unit", JsonValue.Create(unit)));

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

    /// <summary>The names and elevations that the window for several levels would make, in metres.</summary>
    public static PlannedLevel[] AddLevelsPlan(LevelList list, JsonObject window) => NativeCore.Call(new JsonObject
    {
        ["do"] = "add_levels_plan",
        ["saved"] = Edits.Json(list),
        ["unit"] = list.Unit,
        ["written"] = list.Unit,
        ["window"] = window,
    }).Deserialize<PlannedLevel[]>(Names)!;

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

    /// <summary>How doors and windows share opening elevations. Other objects are left out.</summary>
    public OpeningGroups OpeningGroups(IEnumerable<Guid> ids) =>
        Read<OpeningGroups>("opening_groups", ("ids", new JsonArray([.. ids.Select(id => JsonValue.Create(id.ToString()))])));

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
