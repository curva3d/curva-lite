using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

// The settings of each kind of object. Static fields are made in the order in which they stand here, so they stay in one file.
internal sealed partial record SettingField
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
        // Only a sloped slab has edges to cut. "style" takes the edge from the slab style.
        new("slope_edge", "Edge cut on a slope", FieldKind.Choice, ("plumb", "Plumb"), ("square", "Square to the slope"), ("level", "Level"), ("style", "By style")),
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
        new("form", "Type", FieldKind.Choice, ("shed", "Shed"), ("gable", "Gable"), ("hip", "Hip"), ("by_edge", "By edge")),
        new("slope", "Slope angle", FieldKind.Angle),
        new("edge_slopes", "Edges with their own slope", FieldKind.EdgeSlopes),
        new("height", "Height", FieldKind.AutomaticLength),
        new("ridge_along", "Ridge along", FieldKind.Choice, ("longer", "The longer side"), ("first_edge", "The first edge"), ("across", "Across it")),
        new("rise_direction", "Direction of the shed slope", FieldKind.Angle),
        new("edge_cut", "Cut at the eaves", FieldKind.Choice, ("plumb", "Plumb"), ("square", "Square to the slope")),
        new("cut_height", "Flat cut-off height, 0 for none", FieldKind.Length),
        new("ridge_offset", "Ridge moved from the middle, 0 for none", FieldKind.Length),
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
        // A spiral stair has these three.
        new("radius", "Radius", FieldKind.Length) { From = ObjectKind.Stair },
        new("angle", "Turning angle", FieldKind.Angle) { From = ObjectKind.Stair },
        new("clockwise", "Clockwise", FieldKind.Toggle) { From = ObjectKind.Stair },
        new("alignment", "Alignment", FieldKind.Choice, Sides) { From = ObjectKind.Stair },
        new("steps", "Number of steps", FieldKind.AutomaticCount),
        new("tread", "Tread", FieldKind.Length),
        new("riser", "Riser", FieldKind.ShownLength),
        new("note", "Comfort rule", FieldKind.Note),
        new("first_step", "First step number", FieldKind.Whole),
        new("elevation", "Elevation", FieldKind.Length),
        // Flights that are flat landings, by number from 1: "2" or "2 3". Empty means none.
        new("flat_flights", "Flat flights", FieldKind.Text) { From = ObjectKind.Stair },
        // The slab where the stair meets a floor. 0 is the slab of the style.
        new("top_thickness", "Slab thickness at the top", FieldKind.Length) { From = ObjectKind.Stair },
        new("bottom_thickness", "Slab thickness at the bottom", FieldKind.Length) { From = ObjectKind.Stair },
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
}
