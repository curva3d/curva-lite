using System.Text.Json;
using CurvaLite.Core;

namespace CurvaLite;

/// <summary>Where a section looks, and what limits it. The first limit is the cut.</summary>
internal sealed record SectionView(double[] Looks, SectionLimit[] Limits)
{
    /// <summary>The limits of each piece of a line with jogs. Without jogs it is empty.</summary>
    public SectionLimit[][] Pieces { get; init; } = [];
}

/// <summary>The sizes of an object that are shown, not typed, in metres. What it does not have is null.</summary>
internal sealed record ShownSizes(double Volume, double? Thickness = null, double? Area = null, double? Length = null, double? Perimeter = null, StairFacts? Stair = null, double[]? Position = null)
{
    /// <summary>The slope of a roof in degrees, also when its height decides it.</summary>
    public double? Slope { get; init; }

    /// <summary>The length of the ridge of a roof.</summary>
    public double? RidgeLength { get; init; }

    /// <summary>The area of each slope of a roof.</summary>
    public double[]? SlopeAreas { get; init; }
}

/// <summary>What Curva Lite last wrote for an object, to compare with what Rhino has now.</summary>
internal sealed record Tracked(
    ObjectRecord Record,
    Frame Frame,
    double Length,
    WallHandles? WallHandles,
    DoorHandles? DoorHandles)
{
    /// <summary>The block definition it uses.</summary>
    public Guid Definition { get; init; }

    /// <summary>The text of the record on its block, which can be from before the file got another unit.</summary>
    public string? Saved { get; init; }

    /// <summary>Whether it is an opening with a cut depth that its shape does not show.</summary>
    public bool HidesCutDepth { get; init; }

    public SectionHandles? SectionHandles { get; init; }

    /// <summary>The corners of a slab: those of its boundary and then those of each hole, for each piece, in metres.</summary>
    public double[][][]? SlabCorners { get; init; }

    /// <summary>The middle of the highest edge of a roof, and how high that is above its eaves, in metres.</summary>
    public (double[] Top, double Rise)? RoofRidge { get; init; }

    /// <summary>How many holes each piece of a slab has.</summary>
    public int[] SlabHoles { get; init; } = [];

    /// <summary>The layers of a slab, as thick as they are in it.</summary>
    public SlabLayer[] SlabLayers { get; init; } = [];

    public ShownSizes? Sizes { get; init; }

    /// <summary>The bottom and top of a column, or the ends of the line of a beam, in metres.</summary>
    public double[][]? MemberEnds { get; init; }

    /// <summary>Where a stair starts, turns and ends, or the points of the path of a railing, in metres.</summary>
    public double[][]? PathPoints { get; init; }

    /// <summary>The points a user drags on a space.</summary>
    public SpaceHandles? SpaceHandles { get; init; }

    /// <summary>What is drawn of a space, in its frame.</summary>
    public DrawnSpace? Space { get; init; }

    /// <summary>What is drawn of a tag, in its frame.</summary>
    public DrawnTag? Tag { get; init; }

    /// <summary>The height, in metres, that says on which level it is: for a tag that of its object.</summary>
    public double Base { get; init; }

    /// <summary>The points a user drags on a guide.</summary>
    public GuideHandles? GuideHandles { get; init; }

    /// <summary>Where a guide shows: <c>nowhere</c>, <c>every_level</c> or <c>current_plane</c>.</summary>
    public string? Shows { get; init; }

    /// <summary>Whether a guide is drawn over the objects in front of it.</summary>
    public bool InFront { get; init; }

    /// <summary>The blocks that draw a furniture, an element or an annotation.</summary>
    public BlockSource? Blocks { get; init; }

    /// <summary>How much larger its blocks are than they were drawn, in x, y and z.</summary>
    public double[]? BlockScale { get; init; }

    /// <summary>What a section line shows.</summary>
    public SectionView? SectionView { get; init; }

    /// <summary>The layer its parts are on.</summary>
    public int Layer { get; init; } = -1;

    public ObjectKind Kind => Record.Kind;

    public static Tracked From(ChangedWall w) =>
        new(ObjectRecord.From(ObjectKind.Wall, w.Record), w.Frame, w.Length, w.Handles, null)
        {
            SlabLayers = w.Layers ?? [],
            Sizes = new ShownSizes(w.Volume, w.Thickness, w.Area, w.Length),
        };

    public static Tracked From(ChangedSlab s) => new(ObjectRecord.From(ObjectKind.Slab, s.Record), s.Frame, 0, null, null)
    {
        SlabCorners = s.Corners,
        SlabHoles = s.Holes,
        SlabLayers = s.Layers,
        Sizes = new ShownSizes(s.Volume, s.Thickness, s.Area),
    };

    public static Tracked From(ChangedRoof r) => new(ObjectRecord.From(ObjectKind.Roof, r.Record), r.Frame, 0, null, null)
    {
        SlabCorners = r.Corners,
        RoofRidge = r.Top is { } top ? (top, r.Rise) : null,
        // The corners are the outer ring and then one ring for each hole, so the holes are the rings after the first.
        SlabHoles = [Math.Max(0, r.Corners.Length - 1)],
        SlabLayers = r.Layers,
        Sizes = new ShownSizes(r.Volume, r.Thickness, r.Area) { Slope = r.Slope, RidgeLength = r.RidgeLength, SlopeAreas = r.SlopeAreas },
    };

    public static Tracked From(ChangedMember m) => new(ObjectRecord.FromMember(m.Record), m.Frame, m.Length, null, null)
    {
        MemberEnds = m.Ends,
        Sizes = new ShownSizes(m.Volume, Length: m.Length),
        Blocks = m.Blocks,
        BlockScale = [1, 1, 1],
    };

    public static Tracked From(ChangedStair s)
    {
        ObjectRecord record = ObjectRecord.From(ObjectKind.Stair, s.Record);
        return new(record, s.Frame, 0, null, null)
        {
            PathPoints = s.Points,
            Sizes = new ShownSizes(s.Volume, Stair: new StairFacts(s.Riser * s.Steps, s.Steps, s.Riser, s.Note, true) { Angle = s.Angle }),
        };
    }

    public static Tracked From(ChangedRailing r) => new(ObjectRecord.From(ObjectKind.Railing, r.Record), r.Frame, r.Length, null, null)
    {
        PathPoints = r.Points,
        Sizes = new ShownSizes(r.Volume, Length: r.Length),
    };

    public static Tracked From(ChangedCurtainWall w) =>
        new(ObjectRecord.From(ObjectKind.CurtainWall, w.Record), w.Frame, w.Length, w.Handles, null)
        {
            Sizes = new ShownSizes(w.Volume, w.Thickness, w.Area, w.Length),
        };

    public static Tracked From(ChangedSpace s) => new(ObjectRecord.From(ObjectKind.Space, s.Record), s.Frame, 0, null, null)
    {
        SpaceHandles = s.Handles,
        Space = s.Drawn,
        Base = s.Frame.Origin[2],
        Sizes = new ShownSizes(s.Volume, Area: s.Area, Perimeter: s.Perimeter),
    };

    public static Tracked From(ChangedTag t) => new(ObjectRecord.From(ObjectKind.Tag, t.Record), t.Frame, 0, null, null)
    {
        Tag = t.Drawn,
        Base = t.Base,
        Sizes = new ShownSizes(0, Position: t.Frame.Origin),
    };

    public static Tracked From(ChangedSection s) =>
        new(ObjectRecord.From(ObjectKind.Section, s.Record), s.Frame, s.Handles.Length, null, null)
        {
            SectionHandles = s.Handles,
            SectionView = new SectionView(s.Looks, s.Limits) { Pieces = s.Pieces },
        };

    public static Tracked From(ChangedFurniture f) => new(ObjectRecord.From(ObjectRecordKind(f.Record), f.Record), f.Frame, 0, null, null)
    {
        Sizes = new ShownSizes(f.Volume, Position: f.Point),
        Base = f.Point[2],
        Blocks = f.Blocks,
        BlockScale = f.Scale,
    };

    /// <summary>What kind of object a record of furniture, an element or an annotation is.</summary>
    internal static ObjectKind ObjectRecordKind(JsonElement record) => record.GetProperty("kind").GetString() switch
    {
        "element" => ObjectKind.Element,
        "annotation" => ObjectKind.Annotation,
        _ => ObjectKind.Furniture,
    };

    public static Tracked From(ChangedGuide g) => new(ObjectRecord.From(ObjectKind.Guide, g.Record), g.Frame, GuideLength(g.Handles), null, null)
    {
        GuideHandles = g.Handles,
        Shows = g.Shows,
        InFront = g.InFront,
        Base = g.Frame.Origin[2],
    };

    private static double GuideLength(GuideHandles h) => Math.Sqrt(Math.Pow(h.End[0] - h.Start[0], 2) + Math.Pow(h.End[1] - h.Start[1], 2));

    /// <summary>Every object that changed.</summary>
    public static IEnumerable<Tracked> From(Changes changes) =>
        [.. changes.Walls.Select(From), .. changes.Doors.Select(From), .. changes.Slabs.Select(From), .. changes.Roofs.Select(From),
            .. changes.Members.Select(From), .. changes.Stairs.Select(From), .. changes.Railings.Select(From),
            .. changes.CurtainWalls.Select(From), .. changes.Spaces.Select(From), .. changes.Tags.Select(From),
            .. changes.Sections.Select(From), .. changes.Guides.Select(From), .. changes.Furniture.Select(From)];

    public static Tracked From(ChangedDoor d)
    {
        ObjectRecord record = ObjectRecord.FromDoor(d.Record);
        return new(record, d.Frame, 0, null, d.Handles)
        {
            HidesCutDepth = record.Kind == ObjectKind.Opening && d.NotShown.Contains("cut_depth"),
            Sizes = new ShownSizes(d.Volume, Area: d.Area),
            Blocks = d.Blocks,
            BlockScale = [1, 1, 1],
        };
    }
}