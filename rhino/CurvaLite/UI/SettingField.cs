using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Input;

namespace CurvaLite.UI;

/// <summary>How a setting is shown and typed.</summary>
internal enum FieldKind
{
    Text,
    Toggle,
    Length,

    /// <summary>A length that can be left to Curva Lite.</summary>
    AutomaticLength,

    /// <summary>A place in the model as X, Y and Z.</summary>
    Position,
    Percent,

    /// <summary>A whole number that can be left to Curva Lite.</summary>
    AutomaticCount,

    /// <summary>A whole number, also 0 or below.</summary>
    Whole,

    /// <summary>An angle in degrees.</summary>
    Angle,

    /// <summary>A number above 0 without a unit.</summary>
    Number,
    Choice,

    /// <summary>A choice from the wall styles of the document.</summary>
    WallStyle,

    /// <summary>A choice from the slab styles of the document.</summary>
    SlabStyle,

    /// <summary>A choice from the roof styles of the document.</summary>
    RoofStyle,

    /// <summary>A choice from the column styles of the document.</summary>
    ColumnStyle,

    /// <summary>A choice from the beam styles of the document.</summary>
    BeamStyle,

    /// <summary>A choice from the window styles of the document.</summary>
    WindowStyle,

    /// <summary>A choice from the door styles of the document.</summary>
    DoorStyle,

    /// <summary>A choice from the opening styles of the document.</summary>
    OpeningStyle,

    /// <summary>A size of the style of a door or an opening, or <c>Other</c>: a size of its own.</summary>
    Profile,

    /// <summary>A choice from the stair styles of the document.</summary>
    StairStyle,

    /// <summary>A choice from the railing styles of the document.</summary>
    RailingStyle,

    /// <summary>A choice from the curtain wall styles of the document.</summary>
    CurtainWallStyle,

    /// <summary>A choice from the space styles of the document.</summary>
    SpaceStyle,

    /// <summary>A choice from the tag styles of the document.</summary>
    TagStyle,

    /// <summary>A choice from the guide styles of the document.</summary>
    GuideStyle,

    /// <summary>A choice from the table styles of the document.</summary>
    TableStyle,

    /// <summary>A choice from the furniture styles of the document.</summary>
    FurnitureStyle,

    /// <summary>A choice from the element styles of the document.</summary>
    ElementStyle,

    /// <summary>A choice from the annotation styles of the document.</summary>
    AnnotationStyle,

    /// <summary>Three numbers above 0 without a unit: a scale in X, Y and Z.</summary>
    Scale,
    /// <summary>A choice from the styles of opening elevations of the document.</summary>
    OpeningElevationStyle,

    /// <summary>A choice from the levels of the document.</summary>
    Level,

    /// <summary>A choice from the section lines of the document.</summary>
    Section,

    /// <summary>A choice from the styles of section lines of the document.</summary>
    SectionLineStyle,

    /// <summary>A choice from the styles of plan drawings, or of section drawings.</summary>
    PlanViewStyle,
    SectionViewStyle,

    /// <summary>A choice that was made when the object was drawn, so it is only shown.</summary>
    ShownChoice,

    /// <summary>A length that follows from something else, so it is only shown.</summary>
    ShownLength,

    /// <summary>An area, only shown.</summary>
    ShownArea,

    /// <summary>A volume, only shown.</summary>
    ShownVolume,

    /// <summary>Something that the user should know, which is there only when there is something to say.</summary>
    Note,
}

/// <summary>One setting of the core, for the panels and the command line.</summary>
/// <param name="Key">Its name in the core.</param>
/// <param name="Label">Its name for the user.</param>
/// <param name="Kind">How it is shown.</param>
/// <param name="Choices">The core's values and their names, for a choice that is the same in every document.</param>
internal sealed record SettingField(string Key, string Label, FieldKind Kind, params (string Value, string Label)[] Choices)
{
    private static readonly (string, string)[] Sides = [("left", "Left"), ("centre", "Centre"), ("right", "Right")];

    private static readonly SettingField LinkToLevel = new("link_to_level", "Link to level", FieldKind.Toggle);

    /// <summary>Every object of the building has it. Doors, windows and openings have it only once they are drawn.</summary>
    private static readonly SettingField PlanVisibility = new("plan_visibility", "Plan visibility", FieldKind.Choice,
        ("hidden", "Hidden"), ("projection", "Projection"), ("overhead", "Projection with overhead"));

    /// <summary>Where a floor plan cuts a door, a window or an opening.</summary>
    private static readonly SettingField[] PlanCut =
    [
        new("plan_cut", "Plan cut elevation", FieldKind.Choice, ("level", "By level"), ("middle", "Middle"), ("height", "A height")),
        new("plan_cut_height", "Height of the plan cut", FieldKind.Length),
    ];

    private static readonly SettingField LoadBearing = new("load_bearing", "Load bearing", FieldKind.Toggle);

    /// <summary>The places of a profile that can be on its point or line.</summary>
    private static readonly (string, string)[] Places =
    [
        ("top_left", "Top left"), ("top_centre", "Top centre"), ("top_right", "Top right"),
        ("middle_left", "Middle left"), ("middle_centre", "Middle centre"), ("middle_right", "Middle right"),
        ("bottom_left", "Bottom left"), ("bottom_centre", "Bottom centre"), ("bottom_right", "Bottom right"),
    ];

    private static readonly SettingField[] WallFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.WallStyle),
        LoadBearing,
        new("height", "Height", FieldKind.AutomaticLength) { From = ObjectKind.Wall },
        new("elevation", "Elevation", FieldKind.Length),
        new("alignment", "Alignment", FieldKind.Choice, Sides),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("cleanup_radius", "Cleanup radius", FieldKind.AutomaticLength) { From = ObjectKind.Wall },
        new("maximum_extension", "Maximum extension", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("length", "Length", FieldKind.ShownLength),
        new("area", "Area", FieldKind.ShownArea),
        new("thickness", "Thickness", FieldKind.ShownLength),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] DoorFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.DoorStyle),
        new("profile", "Profile", FieldKind.Profile),
        new("width", "Width", FieldKind.Length),
        new("height", "Height", FieldKind.Length),
        new("cut_depth", "Cut depth", FieldKind.AutomaticLength),
        new("alignment", "Alignment", FieldKind.Choice, ("exterior", "Exterior"), ("centre", "Centre"), ("interior", "Interior")),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("horizontal_alignment", "Horizontal alignment", FieldKind.Choice, Sides),
        new("vertical_alignment", "Vertical alignment", FieldKind.Choice, ("bottom", "Bottom"), ("top", "Top")),
        new("elevation", "Elevation", FieldKind.Length),
        new("opens_to", "Opening side", FieldKind.Choice, ("left", "Left"), ("right", "Right")),
        new("hinge", "Hinge", FieldKind.Choice, ("start", "Start"), ("end", "End")),
        new("maximum_aperture", "Maximum aperture", FieldKind.Percent),
        new("aperture", "Aperture", FieldKind.Percent),
        LinkToLevel,
        PlanVisibility,
        .. PlanCut,
    ];

    /// <summary>What is shown of a door, a window or an opening that is drawn: its hole.</summary>
    private static readonly SettingField[] Shown = [new("area", "Area", FieldKind.ShownArea), new("volume", "Volume", FieldKind.ShownVolume)];

    private static readonly SettingField[] DoorsShown = [.. DoorFields, .. Shown];

    private static readonly SettingField[] WindowFields = [.. DoorFields.Where(f => f.Key == "profile" || Starting(ObjectKind.Window).ContainsKey(f.Key)).Select(OfWindow), .. Shown];

    private static readonly SettingField[] SlabFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.SlabStyle),
        LoadBearing,
        new("thickness", "Thickness", FieldKind.ShownLength),
        new("alignment", "Alignment", FieldKind.Choice, ("top", "Top"), ("centre", "Centre"), ("bottom", "Bottom")),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("area", "Area", FieldKind.ShownArea),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] RoofFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.RoofStyle),
        new("form", "Type", FieldKind.Choice, ("shed", "Shed"), ("gable", "Gable"), ("hip", "Hip")),
        new("slope", "Slope angle", FieldKind.Angle),
        new("height", "Height", FieldKind.AutomaticLength),
        new("ridge_along", "Ridge along", FieldKind.Choice, ("longer", "The longer side"), ("first_edge", "The first edge"), ("across", "Across it")),
        new("rise_direction", "Direction of the shed slope", FieldKind.Angle),
        new("thickness", "Thickness", FieldKind.ShownLength),
        new("alignment", "Alignment", FieldKind.Choice, ("top", "Top"), ("centre", "Centre"), ("bottom", "Bottom")),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("area", "Area", FieldKind.ShownArea),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] ColumnFields =
        [.. MemberFields(ObjectKind.Column), new("insertion_point", "Insertion point", FieldKind.Position), new("volume", "Volume", FieldKind.ShownVolume)];

    private static readonly SettingField[] BeamFields =
        [.. MemberFields(ObjectKind.Beam), new("length", "Length", FieldKind.ShownLength), new("volume", "Volume", FieldKind.ShownVolume)];

    private static readonly SettingField[] StairFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.StairStyle),
        // Only before it is drawn it can be left to the levels.
        new("height", "Height", FieldKind.AutomaticLength),
        new("width", "Width", FieldKind.Length),
        new("alignment", "Alignment", FieldKind.Choice, Sides),
        new("steps", "Number of steps", FieldKind.AutomaticCount),
        new("tread", "Tread", FieldKind.Length),
        new("riser", "Riser", FieldKind.ShownLength),
        new("note", "Comfort rule", FieldKind.Note),
        new("first_step", "First step number", FieldKind.Whole),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] RailingFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.RailingStyle),
        LoadBearing,
        new("height", "Height", FieldKind.AutomaticLength) { From = ObjectKind.Railing },
        new("alignment", "Alignment", FieldKind.Choice, Sides),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("length", "Length", FieldKind.ShownLength),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] CurtainWallFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.CurtainWallStyle),
        new("height", "Height", FieldKind.AutomaticLength) { From = ObjectKind.CurtainWall },
        new("alignment", "Alignment", FieldKind.Choice, Sides),
        new("alignment_offset", "Alignment offset", FieldKind.Length),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        new("length", "Length", FieldKind.ShownLength),
        new("area", "Area", FieldKind.ShownArea),
        new("thickness", "Thickness", FieldKind.ShownLength),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] SpaceFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", FieldKind.SpaceStyle),
        new("area_type", "Area type", FieldKind.Choice, ("usable", "Usable"), ("built", "Built")),
        // Without a height it goes up to the next level.
        new("height", "Height", FieldKind.AutomaticLength),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        new("area", "Area", FieldKind.ShownArea),
        new("perimeter", "Perimeter", FieldKind.ShownLength),
        new("volume", "Volume", FieldKind.ShownVolume),
    ];

    private static readonly SettingField[] TagFields =
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("style", "Style", FieldKind.TagStyle),
        new("fixed_position", "Fixed position", FieldKind.Toggle),
        new("orientation", "Orientation", FieldKind.Choice, ("horizontal", "Horizontal"), ("vertical", "Vertical"), ("aligned", "Aligned with object")),
        new("text", "Text", FieldKind.Text),
    ];

    private static readonly SettingField[] SectionFields =
    [
        new("reference", "Reference", FieldKind.Text),
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("elevation", "Elevation", FieldKind.Length),
        new("style", "Style", FieldKind.SectionLineStyle),
        new("depth", "Depth", FieldKind.Length),
    ];

    /// <summary>
    /// The settings of a guide that a command asks for. Its name is the text of its labels. How far up and down it reaches starts
    /// from the levels, so that is only changed afterwards.
    /// </summary>
    private static readonly SettingField[] GuideFields =
    [
        new("name", "Label", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("style", "Style", FieldKind.GuideStyle),
        new("enabled", "Enabled", FieldKind.Toggle),
        new("text_direction", "Text direction", FieldKind.Choice,
            ("by_style", "By style"), ("horizontal", "Horizontal"), ("vertical", "Vertical"), ("along", "Along the guide")),
        new("text_place", "Text place", FieldKind.Choice, ("by_style", "By style"), ("both", "Both ends"), ("start", "Start"), ("end", "End")),
        new("elevation", "Elevation", FieldKind.Length),
    ];

    /// <summary>What a new table asks for.</summary>
    private static readonly SettingField[] TableFields =
    [new("style", "Style", FieldKind.TableStyle), new("dynamic", "Dynamic", FieldKind.Toggle), new("name", "Name", FieldKind.Text),
     new("description", "Description", FieldKind.Text), new("scale", "Scale", FieldKind.Number)];

    private static readonly SettingField[] DrawingFields =
        [new("title", "Title", FieldKind.Text), new("name", "Name", FieldKind.Text), new("description", "Description", FieldKind.Text), new("elevation", "Elevation", FieldKind.Length)];

    /// <summary>How near lines of a plan or a section must be to join, and the angle under which edges count as one. Empty is the tolerance of the file.</summary>
    private static readonly SettingField[] Tolerances =
    [
        new("tolerance", "Absolute tolerance", FieldKind.AutomaticLength),
        new("angle_tolerance", "Angle tolerance", FieldKind.Angle),
    ];

    /// <summary>The settings of a plan drawing.</summary>
    public static readonly IReadOnlyList<SettingField> PlanFields =
    [
        .. DrawingFields,
        new("level", "Level", FieldKind.Level),
        new("cut_plane_height", "Cut plane height", FieldKind.AutomaticLength),
        new("view_depth", "View depth", FieldKind.Choice, ("level", "Level"), ("level_below", "Level below"),
            ("unlimited", "Unlimited"), ("no_projection", "No projection")),
        new("drawing_style", "Style", FieldKind.PlanViewStyle),
        new("plan_type", "Plan type", FieldKind.Choice, ("floor", "Floor plan"), ("ceiling", "Ceiling plan")),
        new("scale", "Scale", FieldKind.Number),
        .. Tolerances,
        new("show_boundary", "Show boundary", FieldKind.Toggle),
        new("auto_update", "Update by itself", FieldKind.Toggle),
    ];

    /// <summary>The settings of an opening elevation.</summary>
    public static readonly IReadOnlyList<SettingField> ElevationFields = [.. DrawingFields, new("style", "Style", FieldKind.OpeningElevationStyle)];

    /// <summary>The settings of a section drawing.</summary>
    public static readonly IReadOnlyList<SettingField> SectionDrawingFields = [.. DrawingFields, new("section", "Section", FieldKind.Section),
        new("drawing_style", "Style", FieldKind.SectionViewStyle), new("show_projection", "Show projection", FieldKind.Toggle),
        new("scale", "Scale", FieldKind.Number), new("auto_update", "Update by itself", FieldKind.Toggle), .. Tolerances];

    private static readonly SettingField[] OpeningFields = [.. DoorFields.Where(f => Starting(ObjectKind.Opening).ContainsKey(f.Key)).Select(OfOpening), .. Shown];

    /// <summary>The kind of object whose style gives an automatic length its value. Null when no style does.</summary>
    public ObjectKind? From { get; init; }

    /// <summary>Whether the user cannot type it.</summary>
    public bool IsOnlyShown => Kind is FieldKind.ShownChoice or FieldKind.ShownLength or FieldKind.ShownArea or FieldKind.ShownVolume or FieldKind.Note;

    /// <summary>Whether it is a choice from a list.</summary>
    public bool IsChoice => IsStyle || Kind is FieldKind.Choice or FieldKind.Level or FieldKind.Section or FieldKind.SectionLineStyle or FieldKind.PlanViewStyle or FieldKind.SectionViewStyle or FieldKind.Profile;

    /// <summary>Whether it is a choice from styles.</summary>
    public bool IsStyle => StyleOf is not null;

    private ObjectKind? StyleOf => Kind switch
    {
        FieldKind.WallStyle => ObjectKind.Wall,
        FieldKind.SlabStyle => ObjectKind.Slab,
        FieldKind.RoofStyle => ObjectKind.Roof,
        FieldKind.ColumnStyle => ObjectKind.Column,
        FieldKind.BeamStyle => ObjectKind.Beam,
        FieldKind.WindowStyle => ObjectKind.Window,
        FieldKind.DoorStyle => ObjectKind.Door,
        FieldKind.OpeningStyle => ObjectKind.Opening,
        FieldKind.StairStyle => ObjectKind.Stair,
        FieldKind.RailingStyle => ObjectKind.Railing,
        FieldKind.CurtainWallStyle => ObjectKind.CurtainWall,
        FieldKind.SpaceStyle => ObjectKind.Space,
        FieldKind.TagStyle => ObjectKind.Tag,
        FieldKind.GuideStyle => ObjectKind.Guide,
        FieldKind.TableStyle => ObjectKind.Table,
        FieldKind.FurnitureStyle => ObjectKind.Furniture,
        FieldKind.ElementStyle => ObjectKind.Element,
        FieldKind.AnnotationStyle => ObjectKind.Annotation,
        FieldKind.OpeningElevationStyle => ObjectKind.OpeningElevation,
        _ => null,
    };

    /// <summary>The name on the command line, which has no spaces.</summary>
    public string Option => string.Concat(Label.Split(' ').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    public static IReadOnlyList<SettingField> Of(ObjectKind kind) => kind switch
    {
        ObjectKind.Wall => WallFields,
        ObjectKind.Door => DoorsShown,
        ObjectKind.Window => WindowFields,
        ObjectKind.Slab => SlabFields,
        ObjectKind.Roof => RoofFields,
        ObjectKind.Column => ColumnFields,
        ObjectKind.Beam => BeamFields,
        ObjectKind.Stair => StairFields,
        ObjectKind.Railing => RailingFields,
        ObjectKind.CurtainWall => CurtainWallFields,
        ObjectKind.Space => SpaceFields,
        ObjectKind.Tag => TagFields,
        ObjectKind.Section => SectionFields,
        ObjectKind.Guide => GuideFields,
        ObjectKind.Table => TableFields,
        ObjectKind.Furniture => FurnitureFields(ObjectKind.Furniture),
        ObjectKind.Element => FurnitureFields(ObjectKind.Element),
        ObjectKind.Annotation => FurnitureFields(ObjectKind.Annotation),
        _ => OpeningFields,
    };

    /// <summary>The settings that the window of a command shows, where it does not have all of them.</summary>
    public static IReadOnlyList<SettingField> OfNew(ObjectKind kind) => kind switch
    {
        // A slab lies as high as its points, its curve or its surface.
        ObjectKind.Slab => [.. SlabFields.Where(f => f.Key != "elevation")],
        ObjectKind.Roof => [.. RoofFields.Where(f => f.Key is not ("elevation" or "rise_direction"))],
        ObjectKind.Door or ObjectKind.Window or ObjectKind.Opening => [.. Of(kind).Where(f => f != PlanVisibility && !PlanCut.Contains(f))],
        // The height and the depth of a section line come from its points.
        ObjectKind.Section => [.. SectionFields.Where(f => f.Key is not ("elevation" or "depth" or "style"))],
        _ => Of(kind),
    };

    /// <summary>The same for an object that is drawn already. Its link to levels is on the page Constraints, as in VisualARQ, and not here.</summary>
    public static IReadOnlyList<SettingField> OfDrawn(ObjectKind kind) => kind switch
    {
        ObjectKind.Tag => [.. TagFields.Take(3), new("position", "Position", FieldKind.Position), .. TagFields.Skip(3)],
        ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation =>
            [.. FurnitureFields(kind).Take(4), new("position", "Position", FieldKind.Position), .. FurnitureFields(kind).Skip(4)],
        ObjectKind.Guide =>
        [
            new("name", "Name", FieldKind.Text), .. GuideFields.Skip(1),
            new("top", "Top elevation", FieldKind.Length), new("bottom", "Bottom elevation", FieldKind.Length),
        ],
        _ => [.. Of(kind).Where(f => f.Key != "link_to_level").Select(f => f.Key == "area_type" ? f with { Kind = FieldKind.ShownChoice } : f)],
    };

    /// <summary>The settings an object starts with.</summary>
    public static JsonObject Starting(ObjectKind kind) =>
        JsonObject.Create(CoreSession.Defaults.GetProperty(kind.Key()).Clone())!;

    /// <summary>
    /// The settings of an object with the sizes that are only shown. Before it is drawn, only the thickness of a slab and the
    /// steps of a stair are known.
    /// </summary>
    public static JsonObject WithSizes(ObjectKind kind, JsonObject settings, ShownSizes? sizes, RhinoDoc doc)
    {
        JsonObject all = settings.DeepClone().AsObject();
        if (kind is ObjectKind.Slab or ObjectKind.Roof)
        {
            LayerStyle? style = StyleStore.Of(doc, kind).FirstOrDefault(s => s.Name == settings["style"]?.GetValue<string>());
            all["thickness"] = sizes?.Thickness ?? style?.Thickness;
            all["area"] = sizes?.Area;
        }
        if (kind is ObjectKind.Column or ObjectKind.Beam)
        {
            MemberSizes.Complete(doc, kind, all);
        }
        if (kind is ObjectKind.Beam or ObjectKind.Railing or ObjectKind.CurtainWall or ObjectKind.Wall)
        {
            all["length"] = sizes?.Length;
        }
        if (kind is ObjectKind.CurtainWall or ObjectKind.Wall)
        {
            (all["area"], all["thickness"]) = (sizes?.Area, sizes?.Thickness);
        }
        if (kind == ObjectKind.Space)
        {
            (all["area"], all["perimeter"]) = (sizes?.Area, sizes?.Perimeter);
        }
        if (kind is ObjectKind.Door or ObjectKind.Window or ObjectKind.Opening)
        {
            all["area"] = sizes?.Area;
        }
        if (kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation)
        {
            all["position"] = sizes?.Position is { } where ? Edits.Numbers(where) : null;
        }
        if (kind == ObjectKind.Tag)
        {
            all["position"] = sizes?.Position is { } at ? Edits.Numbers(at) : null;
            // Without one of its own it shows that of its style.
            all["text"] ??= StyleStore.AllOf(doc, kind).OfType<TagStyle>().FirstOrDefault(s => s.Name == settings["style"]?.GetValue<string>())?.Text;
        }
        if (kind == ObjectKind.Stair && (sizes?.Stair ?? StairFacts(settings, doc)) is { } stair)
        {
            (all["riser"], all["note"]) = (stair.Riser, stair.Note);
            (all[Automatically("height")], all[Automatically("steps")]) = (stair.Height, stair.Steps);
        }
        all["volume"] = sizes?.Volume;
        return all;
    }

    /// <summary>Where <see cref="WithSizes"/> puts what an automatic value is for this object.</summary>
    private static string Automatically(string key) => $"automatic_{key}";

    /// <summary>What follows from the settings of a stair that is drawn on the construction plane of now. Null when they cannot be used.</summary>
    private static StairFacts? StairFacts(JsonObject settings, RhinoDoc doc)
    {
        double plane = doc.Views.ActiveView?.ActiveViewport.ConstructionPlane().OriginZ ?? 0;
        try
        {
            return Models.For(doc).Core.StairFacts(settings, [0, 0, plane / Units.Of(doc).Scale], [], LevelStore.Of(doc).List);
        }
        catch (CoreException)
        {
            return null;
        }
    }

    /// <summary>The names of the sizes of all door and opening styles, and <c>Other</c>, which is nothing.</summary>
    private static (string Value, string Label)[] ProfileNames(RhinoDoc doc) =>
    [
        .. SizesOfStyles(doc, ObjectKind.Door).Concat(SizesOfStyles(doc, ObjectKind.Opening)).Concat(SizesOfStyles(doc, ObjectKind.Window)).Select(s => s.Name).Distinct().Select(n => (n, n)),
        ("", "Other"),
    ];

    private static IEnumerable<NamedSize> SizesOfStyles(RhinoDoc doc, ObjectKind kind) => StyleStore.AllOf(doc, kind).SelectMany(s => SizesOf(s));

    private static NamedSize[] SizesOf(IStyle? style) => style switch
    {
        DoorStyle d => d.Sizes,
        OpeningStyle o => o.Sizes,
        WindowStyle w => [new NamedSize("Default", w.Width, w.Height), .. w.Sizes ?? []],
        _ => [],
    };

    /// <summary>
    /// Change a setting of a door or an opening that is not made yet. A size of the style gives its width and height, a typed width
    /// or height makes the size <c>Other</c>, and another style starts with its first size.
    /// </summary>
    private static void SetOfHole(JsonObject settings, SettingField field, JsonNode? value, RhinoDoc doc)
    {
        settings[field.Key] = value;
        bool window = field.From == ObjectKind.Window || field.Kind == FieldKind.WindowStyle;
        if (window)
        {
            // A window keeps no profile until it has one, and the core leaves the key out of its record then.
            settings.TryAdd("profile", null);
        }
        else if (!settings.ContainsKey("profile"))
        {
            return;
        }
        ObjectKind kind = window ? ObjectKind.Window : settings.ContainsKey("hinge") ? ObjectKind.Door : ObjectKind.Opening;
        string? style = settings["style"]?.GetValue<string>();
        NamedSize[] sizes = SizesOf(StyleStore.AllOf(doc, kind).FirstOrDefault(s => s.Name == style));
        void Take(NamedSize size) => (settings["profile"], settings["width"], settings["height"]) = (size.Name, size.Width, size.Height);
        switch (field.Key)
        {
            case "profile" when value?.GetValue<string>() is { } name && sizes.FirstOrDefault(s => s.Name == name) is { } named:
                Take(named);
                break;
            case "width" or "height":
                settings["profile"] = null;
                break;
            case "style" when window && settings["profile"] is not null:
                // A style without that size leaves the window with its numbers, as `Other`.
                if (sizes.FirstOrDefault(s => s.Name == settings["profile"]?.GetValue<string>()) is { } kept)
                {
                    Take(kept);
                }
                else
                {
                    settings["profile"] = null;
                }

                break;
            case "style" when settings["profile"] is not null && sizes.Length > 0:
                Take(sizes.FirstOrDefault(s => s.Name == settings["profile"]?.GetValue<string>()) ?? sizes[0]);
                break;
        }
    }

    /// <summary>The core's values and their names, for a choice in this document.</summary>
    public (string Value, string Label)[] ChoicesIn(RhinoDoc doc) => Kind switch
    {
        _ when StyleOf is { } kind => [.. StyleStore.AllOf(doc, kind).Select(s => (s.Name, s.Name))],
        FieldKind.Level => Levels(doc),
        FieldKind.SectionLineStyle => [.. StyleLists.Names(doc, StylesOf.Section).Select(n => (n, n))],
        FieldKind.PlanViewStyle => [.. StyleLists.Names(doc, StylesOf.Plan).Select(n => (n, n))],
        FieldKind.SectionViewStyle => [.. StyleLists.Names(doc, StylesOf.SectionView).Select(n => (n, n))],
        FieldKind.Profile when From is ObjectKind.Window => ProfileNames(doc),
        FieldKind.Profile when From is { } kind => MemberSizes.Names(doc, kind),
        FieldKind.Profile => ProfileNames(doc),
        FieldKind.Section => Models.Find(doc) is { } model ? Sections(model) : [],
        _ => Choices,
    };

    /// <summary>The nine places of an outline, and the base point of the block.</summary>
    private static readonly (string, string)[] OutlinePlaces =
    [
        ("base", "Base point of the block"), ("lower_left", "Lower left"), ("lower_middle", "Lower middle"), ("lower_right", "Lower right"),
        ("middle_left", "Middle left"), ("centre", "Centre"), ("middle_right", "Middle right"),
        ("upper_left", "Upper left"), ("upper_middle", "Upper middle"), ("upper_right", "Upper right"),
    ];

    /// <summary>What furniture, an element and an annotation have. An annotation has no height to align or scale, and no volume.</summary>
    private static SettingField[] FurnitureFields(ObjectKind kind) =>
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", kind switch { ObjectKind.Element => FieldKind.ElementStyle, ObjectKind.Annotation => FieldKind.AnnotationStyle, _ => FieldKind.FurnitureStyle }),
        new("rotation", "Rotation", FieldKind.Angle),
        new("scale", "Scale", FieldKind.Scale),
        new("alignment", "Alignment", FieldKind.Choice, OutlinePlaces),
        .. kind == ObjectKind.Annotation ? [] : (SettingField[])[new("vertical", "Vertical alignment", FieldKind.Choice, ("bottom", "Bottom"), ("middle", "Middle"), ("top", "Top"))],
        LinkToLevel,
        .. kind == ObjectKind.Annotation ? [] : (SettingField[])[new("volume", "Volume", FieldKind.ShownVolume)],
    ];

    /// <summary>Change a setting of an object that is not made yet, with what else that changes.</summary>
    public static void Set(JsonObject settings, SettingField field, JsonNode? value, RhinoDoc doc)
    {
        ObjectKind? kind = field.Kind switch { FieldKind.ColumnStyle => ObjectKind.Column, FieldKind.BeamStyle => ObjectKind.Beam, _ => field.From };
        if (kind is ObjectKind.Column or ObjectKind.Beam)
        {
            MemberSizes.Set(doc, kind.Value, settings, field.Key, value);
            return;
        }
        SetOfHole(settings, field, value, doc);
    }

    /// <summary>Whether this says something about these objects.</summary>
    public bool IsUsed(RhinoDoc doc, IReadOnlyList<JsonObject> settings) =>
        From is ObjectKind.Column or ObjectKind.Beam ? MemberSizes.IsUsed(doc, From.Value, Key, settings)
        : Key is not ("profile" or "width" or "height") || !SizeIsFromDefinition(doc, From ?? ObjectKind.Door, settings);

    /// <summary>
    /// Whether these are all doors, or all windows, of Grasshopper styles. Their size is that of the shape that the definition
    /// makes, so a width, a height or a named size would do nothing.
    /// </summary>
    private static bool SizeIsFromDefinition(RhinoDoc doc, ObjectKind kind, IReadOnlyList<JsonObject> settings) =>
        // Only doors and windows have a hinge. The size fields of a window say that they are those of a window.
        settings.Count > 0 && settings.All(s => s.ContainsKey("hinge") && s["style"]?.GetValue<string>() is { } name
            && Gh.GhStyleDialogs.Of(StyleStore.AllOf(doc, kind).FirstOrDefault(style => style.Name == name)) is not null);

    /// <summary>What a column and a beam have both.</summary>
    private static SettingField[] MemberFields(ObjectKind kind) =>
    [
        new("name", "Name", FieldKind.Text),
        new("description", "Description", FieldKind.Text),
        new("tag", "Tag", FieldKind.Text),
        new("style", "Style", kind == ObjectKind.Column ? FieldKind.ColumnStyle : FieldKind.BeamStyle),
        LoadBearing,
        new("profile", "Profile", FieldKind.Profile) { From = kind },
        new("width", "Width", FieldKind.AutomaticLength) { From = kind },
        new("depth", "Depth", FieldKind.AutomaticLength) { From = kind },
        new("web_thickness", "Web thickness", FieldKind.AutomaticLength) { From = kind },
        new("flange_thickness", "Flange thickness", FieldKind.AutomaticLength) { From = kind },
        new("wall_thickness", "Wall thickness", FieldKind.AutomaticLength) { From = kind },
        .. kind == ObjectKind.Column ? (SettingField[])[new("height", "Height", FieldKind.AutomaticLength) { From = kind }] : [],
        new("alignment", "Alignment", FieldKind.Choice, Places),
        new("horizontal_offset", "Horizontal offset", FieldKind.Length),
        new("vertical_offset", "Vertical offset", FieldKind.Length),
        new("rotation", "Rotation", FieldKind.Angle),
        new("mirrored", "Mirrored", FieldKind.Toggle),
        new("elevation", "Elevation", FieldKind.Length),
        LinkToLevel,
        PlanVisibility,
        .. kind == ObjectKind.Column
            ? (SettingField[])[new("insert_mark", "Insert mark in plan", FieldKind.Choice, ("none", "None"), ("triangle", "Triangle"), ("axes", "Axes"), ("circle", "Circle"))]
            : [],
    ];

    /// <summary>A setting of a door as an opening has it: its style is an opening style.</summary>
    private static SettingField OfOpening(SettingField field) =>
        field.Key == "style" ? new(field.Key, field.Label, FieldKind.OpeningStyle) : field;

    /// <summary>A setting of a door as a window has it: its style is in the document, and it gives the size.</summary>
    private static SettingField OfWindow(SettingField field) => field.Key switch
    {
        "style" => new(field.Key, field.Label, FieldKind.WindowStyle),
        "profile" => new(field.Key, field.Label, FieldKind.Profile) { From = ObjectKind.Window },
        "width" or "height" => new(field.Key, field.Label, FieldKind.AutomaticLength) { From = ObjectKind.Window },
        // It turns the order of the leaves round, also of one that has no hinges.
        "hinge" => new(field.Key, "First leaf", FieldKind.Choice, ("start", "Start"), ("end", "End")),
        _ => field,
    };

    /// <summary>The levels of a document by name. With several buildings, the name of the building comes first.</summary>
    public static (string Value, string Label)[] Levels(RhinoDoc doc)
    {
        Building[] buildings = LevelStore.Find(doc)?.List.Buildings ?? [];
        return Distinct(buildings.SelectMany(b => b.Levels.Select(l =>
            (l.Id.ToString(), buildings.Length > 1 ? $"{b.Name}, {l.Name}" : l.Name))));
    }

    private static (string Value, string Label)[] Sections(DocumentModel model) => Distinct(model.Core.Sections().Order.Select(id =>
        (id.ToString(), model.Get(id)?.Record.Settings()["reference"]?.GetValue<string>().Trim() is { Length: > 0 } name ? name : "Section")));

    /// <summary>Number the names that come more than once, so that each can be chosen.</summary>
    private static (string Value, string Label)[] Distinct(IEnumerable<(string Value, string Label)> all)
    {
        Dictionary<string, int> seen = [];
        return [.. all.Select(c =>
        {
            int times = seen[c.Label] = seen.GetValueOrDefault(c.Label) + 1;
            return (c.Value, times == 1 ? c.Label : $"{c.Label} ({times})");
        })];
    }

    /// <summary>A text as a name on the command line, where a space ends what is typed.</summary>
    public static string AsOption(string text) => string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

    /// <summary>
    /// Whether a typed text means a name. On the command line a space is an underscore, and an underscore in front says
    /// that a word is English.
    /// </summary>
    public static bool Means(string typed, string name) =>
        AsOption(typed).TrimStart('_').Equals(AsOption(name).TrimStart('_'), StringComparison.OrdinalIgnoreCase);

    /// <summary>A value as the user sees it. Empty for an automatic one.</summary>
    public string Show(JsonNode? value, RhinoDoc doc) => Kind switch
    {
        _ when value is null => Kind == FieldKind.Profile ? MemberSizes.Other : "",
        // A depth of nothing: no hole in the wall.
        _ when Key == "cut_depth" && value.GetValue<double>() == 0 => "None",
        FieldKind.Length or FieldKind.AutomaticLength or FieldKind.ShownLength => ShowLength(value.GetValue<double>(), doc),
        FieldKind.AutomaticCount => value.ToJsonString(),
        FieldKind.Whole => value.GetValue<int>().ToString(CultureInfo.CurrentCulture),
        FieldKind.Position => string.Join(", ", value.AsArray().Select(v => ShowCoordinate(v!.GetValue<double>(), doc))),
        FieldKind.ShownArea => ShowPower(value.GetValue<double>(), 2, "²", doc),
        FieldKind.ShownVolume => ShowPower(value.GetValue<double>(), 3, "³", doc),
        FieldKind.Number => value.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture),
        FieldKind.Scale => string.Join(", ", value.AsArray().Select(v => v!.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture))),
        FieldKind.Percent => value.GetValue<double>().ToString("0.###", CultureInfo.CurrentCulture) + "%",
        FieldKind.Angle => value.GetValue<double>().ToString("0.######", CultureInfo.CurrentCulture) + "°",
        FieldKind.Level or FieldKind.Section or FieldKind.SectionLineStyle or FieldKind.PlanViewStyle or FieldKind.SectionViewStyle =>
            ChoicesIn(doc).FirstOrDefault(c => c.Value == value.GetValue<string>()).Label ?? "",
        FieldKind.Choice or FieldKind.ShownChoice => Choices.FirstOrDefault(c => c.Value == value.GetValue<string>()).Label ?? value.GetValue<string>(),
        FieldKind.Toggle => value.GetValue<bool>() ? "Yes" : "No",
        _ => value.GetValue<string>(),
    };

    /// <summary>What an automatic value is now, as far as that is the same for all objects.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="settings">The settings of each object.</param>
    /// <param name="scale">How many times larger the objects are than their style, or null when that differs.</param>
    public string Automatic(RhinoDoc doc, IReadOnlyList<JsonObject> settings, double? scale)
    {
        string[] own = [.. settings.Select(s => Show(s[Automatically(Key)], doc)).Distinct()];
        if (own is [{ Length: > 0 } one])
        {
            return $"Automatic ({one})";
        }
        string?[] styles = [.. settings.Select(s => s["style"]?.GetValue<string>()).Distinct()];
        string? style = styles.Length == 1 ? styles[0] : null;
        IStyle? known = From is { } kind ? StyleStore.AllOf(doc, kind).FirstOrDefault(s => s.Name == style) : null;
        double? value = (Key, known) switch
        {
            ("height", LayerStyle wall) => wall.Height,
            ("cleanup_radius", LayerStyle wall) => wall.Thickness / 2,
            ("height", ProfileStyle column) => column.Height,
            (_, ProfileStyle) when settings.Select(s => MemberSizes.Of(doc, From!.Value, s)).Distinct().ToArray() is [var size] =>
                MemberSizes.Value(size, Key),
            ("width", WindowStyle window) => window.Width,
            ("height", WindowStyle window) => window.Height,
            ("height", RailingStyle railing) => railing.Height,
            ("height", CurtainWallStyle wall) => wall.Height,
            _ => null,
        };
        return value * scale is { } length ? $"Automatic ({ShowLength(length, doc)})" : "Automatic";
    }

    /// <summary>What the user typed as a value for the core.</summary>
    /// <returns>False when it cannot be read.</returns>
    public bool Read(string typed, RhinoDoc doc, out JsonNode? value)
    {
        typed = typed.Trim();
        if (Kind is FieldKind.Length or FieldKind.AutomaticLength or FieldKind.AutomaticCount or FieldKind.Percent or FieldKind.Angle or FieldKind.Toggle)
        {
            typed = typed.Replace('_', ' ').Trim();
        }
        if (Key == "cut_depth" && typed.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            value = 0.0;
            return true;
        }
        value = null;
        switch (Kind)
        {
            case FieldKind.Angle when Key == "angle_tolerance" && (typed.Length == 0 || typed.StartsWith("Auto", StringComparison.OrdinalIgnoreCase)):
                return true;
            case FieldKind.AutomaticLength or FieldKind.AutomaticCount when typed.Length == 0 || typed.StartsWith("Auto", StringComparison.OrdinalIgnoreCase):
                return true;
            case FieldKind.Whole:
                bool isWhole = int.TryParse(typed, NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out int whole);
                value = whole;
                return isWhole;
            case FieldKind.AutomaticCount:
                bool isCount = int.TryParse(typed, NumberStyles.None, CultureInfo.CurrentCulture, out int count);
                value = count;
                return isCount && count > 0;
            case FieldKind.Length or FieldKind.AutomaticLength:
                bool isLength = ReadLength(typed, doc, out double length);
                value = length;
                return isLength;
            case FieldKind.Position:
                bool isPlace = ReadPosition(typed, doc, out double[] place);
                value = Edits.Numbers(place);
                return isPlace;
            case FieldKind.Percent or FieldKind.Angle:
                bool isNumber = double.TryParse(typed.TrimEnd('%', '°', ' '), NumberStyles.Float, CultureInfo.CurrentCulture, out double number);
                value = number;
                return isNumber && double.IsFinite(number);
            case FieldKind.Number:
                bool isPlain = double.TryParse(typed, NumberStyles.Float, CultureInfo.CurrentCulture, out double plain);
                value = plain;
                return isPlain && double.IsFinite(plain) && plain > 0;
            case FieldKind.Scale:
                string[] parts = typed.Split(',', ';');
                double[] scales = new double[3];
                bool isScale = parts.Length is 2 or 3 && parts.Select((p, i) => double.TryParse(p, NumberStyles.Float, CultureInfo.CurrentCulture, out scales[i])).All(ok => ok);
                scales[2] = parts.Length == 2 ? 1 : scales[2];
                value = Edits.Numbers(scales);
                return isScale && scales.All(s => double.IsFinite(s) && s > 0);
            case FieldKind.Toggle:
                bool isYes = typed.StartsWith("Y", StringComparison.OrdinalIgnoreCase);
                value = isYes;
                return isYes || typed.StartsWith("N", StringComparison.OrdinalIgnoreCase);
            case var _ when IsChoice:
                (string Value, string Label)[] all = ChoicesIn(doc);
                value = all.FirstOrDefault(c => c.Label == typed || c.Value == typed).Value
                    ?? all.FirstOrDefault(c => Means(typed, c.Label)).Value;
                if (Kind == FieldKind.Profile && value is JsonValue named && named.GetValue<string>().Length == 0)
                {
                    value = null;
                    return true;
                }
                return value is not null;
            default:
                value = typed;
                return true;
        }
    }

    /// <summary>The length that the user typed, in metres.</summary>
    /// <returns>False when it cannot be read.</returns>
    public static bool ReadLength(string typed, RhinoDoc doc, out double metres)
    {
        typed = typed.Trim();
        metres = 0;
        if (typed.Length == 0
            || StringParser.ParseLengthExpession(typed, StringParserSettings.DefaultParseSettings, doc.ModelUnitSystem, out double length) != typed.Length)
        {
            return false;
        }
        metres = length / Units.Of(doc).Scale;
        return true;
    }

    /// <summary>The X, Y and Z that the user typed, in metres.</summary>
    /// <returns>False when they cannot be read.</returns>
    private static bool ReadPosition(string typed, RhinoDoc doc, out double[] metres)
    {
        string[] parts = typed.Split(',', ';');
        metres = new double[3];
        for (int i = 0; i < 3 && parts.Length == 3; i++)
        {
            if (!ReadLength(parts[i], doc, out metres[i]))
            {
                return false;
            }
        }
        return parts.Length == 3;
    }

    /// <summary>A coordinate as Rhino writes those, with a point also where others write a comma, as commas stand between them.</summary>
    private static string ShowCoordinate(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>A length in the document's unit, written as Rhino writes lengths.</summary>
    public static string ShowLength(double metres, RhinoDoc doc) =>
        doc.FormatNumber(metres * Units.Of(doc).Scale, true, true);

    /// <summary>
    /// A length with all its digits, for a list where it is typed. Rhino shows fewer elsewhere, and a board of 12.5 mm
    /// is 0.0125 m.
    /// </summary>
    public static string ShowExactly(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.CurrentCulture)
        + " " + Unit(doc);

    /// <summary>
    /// An area or a volume in metres, or in feet in a file in inches, feet or the like. Nobody measures a room in square
    /// millimetres.
    /// </summary>
    private static string ShowPower(double metres, int power, string mark, RhinoDoc doc)
    {
        bool isImperial = doc.ModelUnitSystem is UnitSystem.Inches or UnitSystem.Feet or UnitSystem.Yards or UnitSystem.Miles or UnitSystem.Mils or UnitSystem.Microinches;
        double scale = isImperial ? RhinoMath.UnitScale(UnitSystem.Meters, UnitSystem.Feet) : 1;
        string digits = new('#', Math.Max(2, doc.ModelDistanceDisplayPrecision));
        return $"{(metres * Math.Pow(scale, power)).ToString($"0.{digits}", CultureInfo.CurrentCulture)} {(isImperial ? "ft" : "m")}{mark}";
    }

    private static string Unit(RhinoDoc doc) => doc.GetUnitSystemName(true, false, true, true);
}
