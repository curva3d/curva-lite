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
internal sealed partial record SettingField(string Key, string Label, FieldKind Kind, params (string Value, string Label)[] Choices)
{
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
        if (kind == ObjectKind.Stair)
        {
            // The core leaves these out of a record while they are not set.
            all.TryAdd("top_thickness", 0.0);
            all.TryAdd("bottom_thickness", 0.0);
            if (all["radius"] is not null)
            {
                all.TryAdd("clockwise", false);
            }
        }
        if (kind == ObjectKind.Stair && (sizes?.Stair ?? StairFacts(settings, doc)) is { } stair)
        {
            all["angle"] = stair.Angle;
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
        : From is ObjectKind.Stair ? IsUsedByStairs(doc, settings)
        : Key is not ("profile" or "width" or "height") || !SizeIsFromDefinition(doc, From ?? ObjectKind.Door, settings);

    /// <summary>
    /// A spiral stair has a radius, a turning angle and a direction, and no side for its line. Only straight flights on a slab
    /// have a thickness at the floors.
    /// </summary>
    private bool IsUsedByStairs(RhinoDoc doc, IReadOnlyList<JsonObject> settings)
    {
        bool IsSpiral(JsonObject s) => s["radius"] is not null;
        return Key switch
        {
            "alignment" => !settings.Any(IsSpiral),
            "top_thickness" or "bottom_thickness" => !settings.Any(s => IsSpiral(s)
                || StyleStore.AllOf(doc, ObjectKind.Stair).OfType<StairStyle>().FirstOrDefault(style => style.Name == s["style"]?.GetValue<string>())?.Boards is not null),
            _ => settings.Count > 0 && settings.All(IsSpiral),
        };
    }

    /// <summary>
    /// Whether these are all doors, or all windows, of Grasshopper styles. Their size is that of the shape that the definition
    /// makes, so a width, a height or a named size would do nothing.
    /// </summary>
    private static bool SizeIsFromDefinition(RhinoDoc doc, ObjectKind kind, IReadOnlyList<JsonObject> settings) =>
        // Only doors and windows have a hinge. The size fields of a window say that they are those of a window.
        settings.Count > 0 && settings.All(s => s.ContainsKey("hinge") && s["style"]?.GetValue<string>() is { } name
            && Gh.GhStyleDialogs.Of(StyleStore.AllOf(doc, kind).FirstOrDefault(style => style.Name == name)) is not null);
}
