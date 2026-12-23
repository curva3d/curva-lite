using System.Text.Json;
using System.Text.Json.Serialization;

namespace CurvaLite.Core;

/// <summary>One layer of a style. Its kind is <c>core</c> or <c>finish</c>.</summary>
internal sealed record StyleLayer(string Name, double Thickness, string Kind)
{
    /// <summary>Where the layer wraps round the wall: none, openings, ends or both.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Wrap { get; init; }

    /// <summary>What the layer does, for information only: structure, insulation, finish or decoration. Null is none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Function { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Choice>? Attributes { get; init; }
}

/// <summary>Two walls or beams of the same style that join, and how far apart the edges can be that they share.</summary>
internal sealed record Joint(Guid[] Walls, double Near);

/// <summary>
/// A style of walls or slabs. Its layers go from the right of the wall to its left, or from the top of the slab to its
/// bottom. Only a wall style has a height.
/// </summary>
internal sealed record LayerStyle(
    string Name, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Height, StyleLayer[] Layers) : IStyle
{
    [JsonIgnore]
    public double Thickness => Layers.Sum(l => l.Thickness);

    public IStyle Named(string name) => this with { Name = name };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StyleAttributes? Attributes { get; init; }

    public IStyle Looking(StyleAttributes attributes) => this with { Attributes = attributes };

    /// <summary>The Grasshopper definition that makes the shape in place of the layers.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Gh.GhStyle? Grasshopper { get; init; }
}

/// <summary>The wall styles or the slab styles of a file, as they are saved in it.</summary>
internal sealed record StyleList(int Version, LayerStyle[] Styles) : IStyleList
{
    IReadOnlyList<IStyle> IStyleList.All => Styles;
}

/// <summary>
/// Where an object stands, in metres: its block is placed here. The x axis is level. An object that does not stand upright
/// also has the directions of its own x and y axes.
/// </summary>
internal sealed record Frame(double[] Origin, double[] XAxis, double[][]? Axes = null);

/// <summary>The points a user drags on a wall or a curtain wall, in metres.</summary>
internal sealed record WallHandles(double[] Start, double[] End, double[] Top, double[] Bottom, double[]? Unextend = null);

/// <summary>The middle of each side of an opening, in metres.</summary>
internal sealed record SideHandles(double[] Start, double[] End, double[] Top, double[] Bottom);

/// <summary>
/// The points a user drags, in metres. A door or a window has an opening side, and the left, the centre and the right of its
/// base. An opening has sides.
/// </summary>
internal sealed record DoorHandles(double[] Point, double[]? OpeningSide, double[][]? Base, SideHandles? Sides);

/// <summary>A wall that changed. It is <c>Scale</c> times larger than its solid says.</summary>
internal sealed record ChangedWall(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, double[][][] LayerLines,
    string Material, double Length, WallHandles Handles)
{
    /// <summary>Its length times its height without the openings.</summary>
    public double Area { get; init; }

    /// <summary>All its layers together.</summary>
    public double Thickness { get; init; }

    /// <summary>Its volume without the openings.</summary>
    public double Volume { get; init; }

    /// <summary>How to run the definition of its style, for a wall of a Grasshopper style. Rhino then makes the shape.</summary>
    public Gh.GhRun? Grasshopper { get; init; }

    /// <summary>What cuts that shape, in the frame, in the sizes of the solid.</summary>
    public JsonElement[]? Holes { get; init; }

    /// <summary>How much a wall with a solid of its own is stretched, along its line and upwards.</summary>
    public double[]? Stretch { get; init; }

    /// <summary>A solid for each layer, when they look different.</summary>
    public SolidPart[] Parts { get; init; } = [];

    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }

    /// <summary>The layers with the thickness of each, to type one for this wall.</summary>
    public SlabLayer[]? Layers { get; init; }
}

/// <summary>One solid of a door, a railing or a curtain wall.</summary>
internal sealed record SolidPart(JsonElement Body, string Material, string Part);

/// <summary>A door or an opening that changed. It is <c>Scale</c> times larger than its parts and outline say.</summary>
internal sealed record ChangedDoor(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, SolidPart[] Parts, double[][][] Outline,
    bool InWall, DoorHandles Handles, string[] NotShown, BlockSource? Blocks = null)
{
    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }

    /// <summary>How to run the definition of its style, for a door or window of a Grasshopper style. Rhino then makes the shape.</summary>
    public Gh.GhRun? Grasshopper { get; init; }

    /// <summary>The width and height that the core has for the box of that shape, which is the size of the hole.</summary>
    public double[]? HoleBox { get; init; }

    /// <summary>The same for the corners of the curve that cuts the hole, where a curve does.</summary>
    public double[][]? HoleShape { get; init; }

    /// <summary>The area of its hole seen from the front, and the volume it takes out of its wall. Shown only.</summary>
    public double Area { get; init; }

    /// <summary>See <see cref="Area"/>.</summary>
    public double Volume { get; init; }
}

/// <summary>
/// A slab that changed. It is <c>Scale</c> times larger than its solid says; the other sizes are real ones. The corners are
/// those of its boundary and then those of each hole, for one piece after the other. <c>Holes</c> is how many holes each
/// piece has.
/// </summary>
internal sealed record ChangedSlab(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, double[][][] LayerLines,
    string Material, double Thickness, double Area, double Volume, double[][][] Corners, int[] Holes, SlabLayer[] Layers)
{
    /// <summary>A solid for each layer, when they look different.</summary>
    public SolidPart[] Parts { get; init; } = [];

    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>
/// A roof that changed. It is <c>Scale</c> times larger than its solid says; the other sizes are real ones. The area is seen from above,
/// the thickness is square to a slope, and <c>SlopeAreas</c> has the area of each slope. The corners are those of its boundary.
/// </summary>
internal sealed record ChangedRoof(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, double[][][] LayerLines,
    string Material, double Thickness, double Area, double[] SlopeAreas, double RidgeLength, double Slope, double Volume,
    double[][][] Corners, SlabLayer[] Layers, double Rise = 0, double[]? Top = null)
{
    /// <summary>A solid for each layer and slope, when the layers look different.</summary>
    public SolidPart[] Parts { get; init; } = [];

    /// <summary>How its parts look, by name, and without a name the rest. Null when all looks as the object itself says.</summary>
    public Dictionary<string, Dictionary<string, Choice>>? Looks { get; init; }
}

/// <summary>A layer of one slab: how thick it is there, and whether that is not the thickness of the style.</summary>
internal sealed record SlabLayer(string Name, double Thickness, bool IsOwn);

/// <summary>The points a user drags on a section line, in metres.</summary>
internal sealed record SectionHandles(double[] Start, double[] End, double[] Depth, double[] Turn)
{
    /// <summary>The points where the line steps aside, and where the texts at its ends stand. Older answers have none.</summary>
    public double[][] Jogs { get; init; } = [];

    public double[]? StartText { get; init; }

    public double[]? EndText { get; init; }

    public double Length => Math.Sqrt(Math.Pow(End[0] - Start[0], 2) + Math.Pow(End[1] - Start[1], 2));
}

/// <summary>An upright plane that limits what a section shows: a point on it, and the direction to what stays.</summary>
internal sealed record SectionLimit(double[] Point, double[] Keeps);

/// <summary>A text, level and centred on its place. When it is turned, it reads against the x axis.</summary>
internal sealed record SectionText(string Text, double[] At, double Height, bool Turned);

/// <summary>
/// A section line that changed. It is <c>Scale</c> times larger than its lines and texts say. The first limit is the cut.
/// </summary>
internal sealed record ChangedSection(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, double[][][] Lines, SectionText[] Texts,
    SectionHandles Handles, double[] Looks, SectionLimit[] Limits)
{
    /// <summary>Closed outlines in the frame that are filled, and the blocks that stand at the ends.</summary>
    public double[][][] Fills { get; init; } = [];

    public SectionBlock[] Blocks { get; init; } = [];

    /// <summary>Its style, whole. Older answers have none.</summary>
    public JsonElement Style { get; init; }

    /// <summary>The limits of each piece of a line with jogs, the first piece first. Without jogs it is empty.</summary>
    public SectionLimit[][] Pieces { get; init; } = [];
}

/// <summary>A block that stands at an end of a section line, in its frame.</summary>
internal sealed record SectionBlock(string Name, double[] At, double[] Up, double Scale, bool Mirrored);

/// <summary>The section lines by reference, and the reference for a new one.</summary>
internal sealed record SectionList(Guid[] Order, string Next);

/// <summary>Something the user must know about an object, such as why its shape could not be made.</summary>
internal sealed record Problem(Guid Id, string Message);

/// <summary>
/// Everything an edit changed. The styles are null when none changed. <c>Untouched</c> is how many of the areas to add to slabs,
/// or to take away, touched none of them.
/// </summary>
internal sealed record Changes(
    ChangedWall[] Walls, ChangedDoor[] Doors, ChangedSlab[] Slabs, ChangedMember[] Members, ChangedStair[] Stairs,
    ChangedRailing[] Railings, ChangedCurtainWall[] CurtainWalls, ChangedSpace[] Spaces, ChangedTag[] Tags, ChangedSection[] Sections, ChangedGuide[] Guides, ChangedFurniture[] Furniture,
    Guid[] Removed, StyleList? Styles, StyleList? SlabStyles, ProfileList? ColumnStyles, ProfileList? BeamStyles,
    WindowStyleList? WindowStyles, DoorStyleList? DoorStyles, OpeningStyleList? OpeningStyles, StairStyleList? StairStyles, RailingStyleList? RailingStyles,
    CurtainWallStyleList? CurtainWallStyles, SpaceStyleList? SpaceStyles, TagStyleList? TagStyles, TableStyleList? TableStyles,
    GuideStyleList? GuideStyles, FurnitureStyleList? FurnitureStyles, FurnitureStyleList? ElementStyles,
    FurnitureStyleList? AnnotationStyles, ElevationStyleList? OpeningElevationStyles, OwnProfileList? OwnProfileStyles, TableList? Tables, Problem[] Problems, int Untouched,
    System.Text.Json.Nodes.JsonNode? DocumentFields = null)
{
    /// <summary>Roofs that are new or changed.</summary>
    public ChangedRoof[] Roofs { get; init; } = [];

    /// <summary>All roof styles, when one of them changed and after loading.</summary>
    public StyleList? RoofStyles { get; init; }

    /// <summary>The styles of a kind of object, or null when none changed.</summary>
    public IStyleList? StylesOf(ObjectKind kind) => kind switch
    {
        ObjectKind.Table => TableStyles,
        ObjectKind.Slab => SlabStyles,
        ObjectKind.Roof => RoofStyles,
        ObjectKind.Column => ColumnStyles,
        ObjectKind.Beam => BeamStyles,
        ObjectKind.Window => WindowStyles,
        ObjectKind.Door => DoorStyles,
        ObjectKind.Opening => OpeningStyles,
        ObjectKind.Stair => StairStyles,
        ObjectKind.Railing => RailingStyles,
        ObjectKind.CurtainWall => CurtainWallStyles,
        ObjectKind.Space => SpaceStyles,
        ObjectKind.Tag => TagStyles,
        ObjectKind.Guide => GuideStyles,
        ObjectKind.Furniture => FurnitureStyles,
        ObjectKind.Element => ElementStyles,
        ObjectKind.Annotation => AnnotationStyles,
        ObjectKind.OpeningElevation => OpeningElevationStyles,
        ObjectKind.OwnProfile => OwnProfileStyles,
        _ => Styles,
    };
}

/// <summary>
/// The light shape of an object for the live preview. A space also has what is drawn of it, and a tag or a guide its labels.
/// Their details are only about the edges of the texts.
/// </summary>
internal sealed record PreviewObject(
    Guid Id, Frame Frame, double[][][] Lines, double[][][] Details, double? Length, DrawnSpace? Space = null, GuideLabel[]? Labels = null)
{
    public bool HasTexts => Space is not null || Labels is { Length: > 0 };
}

/// <summary>What an edit would change. The styles are null when none would.</summary>
internal sealed record Preview(
    PreviewObject[] Objects, StyleList? Styles, StyleList? SlabStyles, ProfileList? ColumnStyles, ProfileList? BeamStyles,
    WindowStyleList? WindowStyles, DoorStyleList? DoorStyles, OpeningStyleList? OpeningStyles, StairStyleList? StairStyles, RailingStyleList? RailingStyles,
    CurtainWallStyleList? CurtainWallStyles, SpaceStyleList? SpaceStyles, TagStyleList? TagStyles, TableStyleList? TableStyles,
    GuideStyleList? GuideStyles, FurnitureStyleList? FurnitureStyles, FurnitureStyleList? ElementStyles,
    FurnitureStyleList? AnnotationStyles, ElevationStyleList? OpeningElevationStyles, OwnProfileList? OwnProfileStyles, Guid[] Removed)
{
    /// <summary>All roof styles, when one of them would change.</summary>
    public StyleList? RoofStyles { get; init; }

    /// <summary>The styles of a kind of object, or null when none would change.</summary>
    public IStyleList? StylesOf(ObjectKind kind) => kind switch
    {
        ObjectKind.Table => TableStyles,
        ObjectKind.Slab => SlabStyles,
        ObjectKind.Roof => RoofStyles,
        ObjectKind.Column => ColumnStyles,
        ObjectKind.Beam => BeamStyles,
        ObjectKind.Window => WindowStyles,
        ObjectKind.Door => DoorStyles,
        ObjectKind.Opening => OpeningStyles,
        ObjectKind.Stair => StairStyles,
        ObjectKind.Railing => RailingStyles,
        ObjectKind.CurtainWall => CurtainWallStyles,
        ObjectKind.Space => SpaceStyles,
        ObjectKind.Tag => TagStyles,
        ObjectKind.Guide => GuideStyles,
        ObjectKind.Furniture => FurnitureStyles,
        ObjectKind.Element => ElementStyles,
        ObjectKind.Annotation => AnnotationStyles,
        ObjectKind.OpeningElevation => OpeningElevationStyles,
        ObjectKind.OwnProfile => OwnProfileStyles,
        _ => Styles,
    };
}

/// <summary>
/// A level. Its elevation is from its building, and its cut plane height from the level. When it is linked, objects on it
/// move along with it. The offsets move the top and the bottom of what it hides when it is hidden, and a sub-level has the
/// level that it lies in as its parent.
/// </summary>
internal sealed record Level(
    Guid Id,
    string Name,
    double Elevation,
    double CutPlaneHeight,
    bool Linked,
    double TopOffset = 0,
    double BottomOffset = 0,
    Guid? Parent = null);

/// <summary>
/// A building with its levels, from the lowest to the highest. Its boundary is the outline that the building stands in, or
/// null.
/// </summary>
internal sealed record Building(Guid Id, string Name, double Elevation, Level[] Levels, double[][]? Boundary = null);

/// <summary>The buildings of a file, as they are saved in it, and how many of the file's units were in a metre then.</summary>
internal sealed record LevelList(int Version, double? Unit, Building[] Buildings);

/// <summary>Where a level and its cut plane are, from zero in the model. The top level has no height.</summary>
internal sealed record LevelPlace(Guid Id, double? Height, double Z, double CutZ);

/// <summary>The buildings and levels of a file, and what the user must know about them, or null.</summary>
internal sealed record FileLevels(LevelList List, LevelPlace[] Places, string? Note)
{
    public LevelPlace? Place(Guid? level) => Array.Find(Places, p => p.Id == level);
}

/// <summary>What a floor plan shows of an object besides its solid: lines in its frame, and texts in the model.</summary>
internal sealed record CutLines(Guid Id, Frame Frame, double[][][] Lines, PlanText[] Texts);

/// <summary>A door, window or opening that a floor plan cuts at a height of its own: how far it has to be moved up to be cut with everything
/// else, its lower edge, the corners of its hole and its swing, in the model.</summary>
internal sealed record OwnCut(Guid Id, Guid? Wall, double Shift, double Low, double[][] Hole, double[][][] Lines);

/// <summary>A wall a door would snap into.</summary>
internal sealed record Snap(Guid Wall, double At, double Distance);

/// <summary>What a view does with the levels: which it hides, which is current and whose cut plane is on.</summary>
internal sealed record LevelView(Guid[] Hidden, Guid? Current, Guid? Cut, bool EnvironmentHidden = false, bool Ceiling = false);

/// <summary>Heights that a view shows, from zero in the model. Without a limit it goes on for ever.</summary>
internal sealed record Band(double? Low, double? High);

/// <summary>The walls that a door can go into.</summary>
/// <param name="Heights">Only those with a part at one of these heights, in metres. Null is all.</param>
/// <param name="Hidden">Not these, whatever their height.</param>
internal sealed record SeenWalls(Band[]? Heights, Guid[] Hidden)
{
    public static readonly SeenWalls All = new(null, []);
}

/// <summary>What a view does with the levels, and the heights that are left to see, from low to high.</summary>
internal sealed record SeenLevels(LevelView View, Band[] Bands, SeenPiece[]? Pieces = null);

/// <summary>An edge of the plan that a piece keeps: the side of the line through a point that its direction points to.</summary>
internal sealed record SeenSide(double[] Point, double[] Keeps);

/// <summary>Heights, within some sides of the plan, that a view shows. Without sides it is everywhere.</summary>
internal sealed record SeenPiece(double? Low, double? High, SeenSide[] Sides);

/// <summary>A level that the window for several levels would make: its elevation is from its building, in metres.</summary>
internal sealed record PlannedLevel(string Name, double Elevation, bool Clashes);
