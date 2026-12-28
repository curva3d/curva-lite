using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>The control points of walls, doors, openings, windows, slabs, columns, beams, stairs, railings, curtain walls, spaces, section lines, guides and plan drawings.</summary>
internal enum HandleKind
{
    StartPoint,
    EndPoint,
    StartArrow,
    EndArrow,
    TopArrow,
    BottomArrow,
    DoorPoint,
    OpeningSide,

    /// <summary>On the base of a door or a window.</summary>
    BaseLeft,
    BaseCentre,
    BaseRight,
    StartSide,
    EndSide,
    TopSide,
    BottomSide,

    /// <summary>A corner of the boundary or of a hole of a slab.</summary>
    SlabCorner,

    /// <summary>A corner of the rectangle of a roof.</summary>
    RoofCorner,

    /// <summary>The arrow on the ridge of a roof, which changes its height.</summary>
    RoofHeight,
    ColumnPoint,
    ColumnTop,
    BeamStart,
    BeamEnd,
    BeamStartArrow,
    BeamEndArrow,

    /// <summary>The position of a piece of furniture, an element or an annotation.</summary>
    FurniturePoint,

    /// <summary>The foot of a stair, where it turns, or its end.</summary>
    StairPoint,

    /// <summary>A point of the path of a railing.</summary>
    RailingPoint,

    /// <summary>The point in the room that a space fills.</summary>
    SpacePoint,
    SpaceLabel,

    /// <summary>A corner of the outline that the user gave a space.</summary>
    SpaceCorner,
    SectionStart,
    SectionEnd,
    SectionDepth,

    /// <summary>A point where a section line steps aside, and the places of its texts.</summary>
    SectionJog,
    SectionStartText,
    SectionEndText,

    /// <summary>On the arrow of a section line. A press on it turns the viewing direction around.</summary>
    SectionTurn,

    /// <summary>The corners of the area of a plan drawing, anticlockwise.</summary>
    AreaCorner1,
    AreaCorner2,
    AreaCorner3,
    AreaCorner4,

    /// <summary>A point of the curve that the area of a plan drawing came from.</summary>
    AreaPoint,

    /// <summary>The top left corner of a table in the model or on a layout.</summary>
    TableCorner,

    /// <summary>The bottom middle of an opening elevation, which moves the whole drawing.</summary>
    DrawingPlace,

    /// <summary>The top left of the title of a plan or section drawing. Dragging it sets how far the title lies from its place.</summary>
    DrawingTitle,
    GuideStart,
    GuideEnd,
    GuideTop,
    GuideBottom,

    /// <summary>At the middle of the top of an extended wall or curtain wall, pointing down. Dragging it lets go of what it reaches.</summary>
    UnextendArrow,

    /// <summary>In the middle of a solid that an object carries.</summary>
    SolidPoint,
}

/// <summary>One control point of one object. Its place comes from the core.</summary>
/// <param name="Direction">Where an arrow points, or zero for a point.</param>
internal sealed record Handle(Guid Id, HandleKind Kind, Point3d Place, Vector3d Direction)
{
    /// <summary>How far an arrow stands from its place, in pixels, so that it does not cover the point there.</summary>
    private const int Away = 16;
    private const int Length = 22;

    /// <summary>A line that turns less than this, in degrees, only follows something curved.</summary>
    private const double Curved = 6;

    /// <summary>Of a slab or a space: 0 for a corner of its boundary, and from 1 for its holes. Then which corner, from 0.</summary>
    public (int Ring, int Number) Corner { get; init; }

    /// <summary>The name of the boundary or the hole that a corner is of. Empty for the boundary of a slab or space in one piece.</summary>
    private string RingName { get; init; } = "";

    /// <summary>Which point of a stair or a railing, from 0 at its start, and its name.</summary>
    public (int Number, string Name) OfPath { get; init; }

    /// <summary>For <see cref="HandleKind.RoofHeight"/>: the height from the eaves to the ridge and the height of the arrow, in metres.</summary>
    private (double Rise, double At) Ridge { get; init; }

    /// <summary>What an object with the points of a wall is: a wall or a curtain wall.</summary>
    private ObjectKind Wall { get; init; }

    /// <summary>The solid that a <see cref="HandleKind.SolidPoint"/> moves.</summary>
    public Guid Solid { get; init; }

    /// <summary>Its name on the command line.</summary>
    public string Name => Kind switch
    {
        HandleKind.SlabCorner or HandleKind.SpaceCorner or HandleKind.RoofCorner => $"{RingName}Corner{Corner.Number + 1}",
        HandleKind.StairPoint or HandleKind.RailingPoint or HandleKind.SolidPoint or HandleKind.SectionJog or HandleKind.AreaPoint => OfPath.Name,
        _ => Kind.ToString(),
    };

    private static string HoleName(int ring) => ring > 0 ? $"Hole{ring}" : "";

    public static Handle[] Of(Tracked item, Units units) => [.. OfObject(item, units), .. SolidHandles.Of(item, units)];

    private static Handle[] OfObject(Tracked item, Units units)
    {
        Guid id = item.Record.Id;
        if (item.WallHandles is { } w)
        {
            (Point3d start, Point3d end) = (units.Point(w.Start), units.Point(w.End));
            Vector3d along = end - start;
            along.Unitize();
            Handle[] all =
            [
                new(id, HandleKind.StartPoint, start, Vector3d.Zero),
                new(id, HandleKind.EndPoint, end, Vector3d.Zero),
                new(id, HandleKind.StartArrow, start, -along),
                new(id, HandleKind.EndArrow, end, along),
                new(id, HandleKind.TopArrow, units.Point(w.Top), Vector3d.ZAxis),
                new(id, HandleKind.BottomArrow, units.Point(w.Bottom), -Vector3d.ZAxis),
                .. w.Unextend is { } down ? (Handle[])[new(id, HandleKind.UnextendArrow, units.Point(down), -Vector3d.ZAxis)] : [],
            ];
            return [.. all.Select(h => h with { Wall = item.Kind })];
        }
        if (item.SlabCorners is { } rings)
        {
            string[] names = [.. item.SlabHoles.SelectMany((holes, piece) =>
                Enumerable.Range(0, holes + 1).Select(ring => (piece > 0 ? $"Piece{piece + 1}" : "") + HoleName(ring)))];
            return [.. rings.SelectMany((ring, r) => ring.Select((p, c) =>
                new Handle(id, item.Kind == ObjectKind.Roof ? HandleKind.RoofCorner : HandleKind.SlabCorner, units.Point(p), Vector3d.Zero) { Corner = (r, c), RingName = names[r] })),
                .. item.RoofRidge is { Top: [_, _, var at] top } ridge
                    ? (Handle[])[new(id, HandleKind.RoofHeight, units.Point(top), Vector3d.ZAxis) { Ridge = (ridge.Rise, at) }] : []];
        }
        if (item.MemberEnds is [double[] first, double[] last])
        {
            return OfMember(id, item.Kind, units.Point(first), units.Point(last));
        }
        if (item.Kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation && item.Sizes?.Position is { } position)
        {
            return [new Handle(id, HandleKind.FurniturePoint, units.Point(position), Vector3d.Zero) { Wall = item.Kind }];
        }
        if (item.PathPoints is { } points)
        {
            bool isStair = item.Kind == ObjectKind.Stair;
            return [.. points.Select((p, i) => new Handle(id, isStair ? HandleKind.StairPoint : HandleKind.RailingPoint, units.Point(p), Vector3d.Zero)
            {
                OfPath = (i, !isStair ? $"Point{i + 1}" : i == 0 ? "StairStart" : i == points.Length - 1 ? "StairEnd" : $"StairTurn{i}"),
            })];
        }
        if (item.SpaceHandles is { } space)
        {
            return
            [
                .. space.Point is { } inRoom ? (Handle[])[new(id, HandleKind.SpacePoint, units.Point(inRoom), Vector3d.Zero)] : [],
                new(id, HandleKind.SpaceLabel, units.Point(space.Label), Vector3d.Zero),
                .. space.Corners.SelectMany((ring, r) => ring.Select((p, c) => (Place: units.Point(p), Number: c)).Where(p => IsCorner(ring, p.Number))
                    .Select(p => new Handle(id, HandleKind.SpaceCorner, p.Place, Vector3d.Zero) { Corner = (r, p.Number), RingName = HoleName(r) })),
            ];
        }
        if (item.SectionHandles is { } l)
        {
            double[] looks = item.SectionView!.Looks;
            return
            [
                new(id, HandleKind.SectionStart, units.Point(l.Start), Vector3d.Zero),
                new(id, HandleKind.SectionEnd, units.Point(l.End), Vector3d.Zero),
                new(id, HandleKind.SectionDepth, units.Point(l.Depth), new Vector3d(looks[0], looks[1], 0)),
                new(id, HandleKind.SectionTurn, units.Point(l.Turn), Vector3d.Zero),
                .. l.Jogs.Select((p, i) => new Handle(id, HandleKind.SectionJog, units.Point(p), Vector3d.Zero) { OfPath = (i, $"Jog{i + 1}") }),
                .. l.StartText is { } st ? (Handle[])[new(id, HandleKind.SectionStartText, units.Point(st), Vector3d.Zero)] : [],
                .. l.EndText is { } et ? (Handle[])[new(id, HandleKind.SectionEndText, units.Point(et), Vector3d.Zero)] : [],
            ];
        }
        if (item.GuideHandles is { } g)
        {
            // The ends of a curved guide cannot be dragged alone, because it would lose its shape.
            Handle[] ends = g.Curved ? [] :
            [
                new(id, HandleKind.GuideStart, units.Point(g.Start), Vector3d.Zero),
                new(id, HandleKind.GuideEnd, units.Point(g.End), Vector3d.Zero),
            ];
            return
            [
                .. ends,
                new(id, HandleKind.GuideTop, units.Point(g.Top), Vector3d.ZAxis),
                new(id, HandleKind.GuideBottom, units.Point(g.Bottom), -Vector3d.ZAxis),
            ];
        }
        if (item.DoorHandles is not { } d)
        {
            return [];
        }
        if (d is { OpeningSide: { } side, Base: [double[] left, double[] centre, double[] right] })
        {
            return
            [
                new(id, HandleKind.BaseLeft, units.Point(left), Vector3d.Zero),
                new(id, HandleKind.BaseCentre, units.Point(centre), Vector3d.Zero),
                new(id, HandleKind.BaseRight, units.Point(right), Vector3d.Zero),
                new(id, HandleKind.OpeningSide, units.Point(side), Vector3d.Zero),
            ];
        }
        Handle point = new(id, HandleKind.DoorPoint, units.Point(d.Point), Vector3d.Zero);
        if (d.Sides is not { } s)
        {
            return [point];
        }
        Vector3d x = new(item.Frame.XAxis[0], item.Frame.XAxis[1], 0);
        return
        [
            point,
            new(id, HandleKind.StartSide, units.Point(s.Start), -x),
            new(id, HandleKind.EndSide, units.Point(s.End), x),
            new(id, HandleKind.TopSide, units.Point(s.Top), Vector3d.ZAxis),
            new(id, HandleKind.BottomSide, units.Point(s.Bottom), -Vector3d.ZAxis),
        ];
    }

    /// <summary>Whether a ring really turns at a point.</summary>
    private static bool IsCorner(double[][] ring, int number)
    {
        Vector2d To(int a, int b) => new(ring[b % ring.Length][0] - ring[a % ring.Length][0], ring[b % ring.Length][1] - ring[a % ring.Length][1]);
        (Vector2d before, Vector2d after) = (To(number + ring.Length - 1, number), To(number, number + 1));
        double turn = Math.Atan2((before.X * after.Y) - (before.Y * after.X), before * after);
        return Math.Abs(turn) > Rhino.RhinoMath.ToRadians(Curved);
    }

    private static Handle[] OfMember(Guid id, ObjectKind kind, Point3d start, Point3d end)
    {
        Vector3d along = end - start;
        along.Unitize();
        return kind == ObjectKind.Column
            ? [new(id, HandleKind.ColumnPoint, start, Vector3d.Zero), new(id, HandleKind.ColumnTop, end, along)]
            :
            [
                new(id, HandleKind.BeamStart, start, Vector3d.Zero),
                new(id, HandleKind.BeamEnd, end, Vector3d.Zero),
                new(id, HandleKind.BeamStartArrow, start, -along),
                new(id, HandleKind.BeamEndArrow, end, along),
            ];
    }

    /// <summary>The core's edit for dragging this point to a place.</summary>
    /// <param name="to">Where to, in metres.</param>
    /// <param name="doc">The document. A door only goes to a wall that its active view shows, and it says what is around a room.</param>
    public JsonObject Edit(double[] to, Rhino.RhinoDoc doc) => Kind switch
    {
        HandleKind.SpacePoint => SpaceEdits.MovePoint(Id, to, SpatialElements.Around(doc)),
        HandleKind.SpaceLabel => SpaceEdits.MoveLabel(Id, to),
        HandleKind.SpaceCorner => SpaceEdits.MoveCorner(Id, Corner.Ring, Corner.Number, to),
        HandleKind.SolidPoint => SolidHandles.Edit(this, to, doc),
        HandleKind.DoorPoint or HandleKind.BaseLeft or HandleKind.BaseCentre or HandleKind.BaseRight => Edit(to, SeenSpace.Walls(doc)),
        _ => Edit(to, SeenWalls.All),
    };

    private JsonObject Edit(double[] to, SeenWalls seen) => Kind switch
    {
        HandleKind.StartPoint => Edits.MoveWallEnd(Id, "start", to, Wall),
        HandleKind.EndPoint => Edits.MoveWallEnd(Id, "end", to, Wall),
        HandleKind.StartArrow => Edits.StretchWall(Id, "start", to, Wall),
        HandleKind.EndArrow => Edits.StretchWall(Id, "end", to, Wall),
        HandleKind.TopArrow => Edits.MoveWallTop(Id, to[2], Wall),
        HandleKind.BottomArrow => Edits.MoveWallBottom(Id, to[2], Wall),
        HandleKind.UnextendArrow => ToolEdits.Unextend([Id], null),
        HandleKind.DoorPoint => Edits.MoveDoor(Id, to, seen),
        HandleKind.BaseLeft => Edits.MoveDoor(Id, to, seen, "left"),
        HandleKind.BaseCentre => Edits.MoveDoor(Id, to, seen, "centre"),
        HandleKind.BaseRight => Edits.MoveDoor(Id, to, seen, "right"),
        HandleKind.OpeningSide => Edits.OpenDoor(Id, to),
        HandleKind.StartSide => Edits.MoveDoorSide(Id, "start", to),
        HandleKind.EndSide => Edits.MoveDoorSide(Id, "end", to),
        HandleKind.TopSide => Edits.MoveDoorSide(Id, "top", to),
        HandleKind.BottomSide => Edits.MoveDoorSide(Id, "bottom", to),
        HandleKind.SlabCorner => Edits.MoveSlabCorner(Id, Corner.Ring, Corner.Number, to),
        HandleKind.RoofCorner => Edits.MoveRoofCorner(Id, Corner.Ring, Corner.Number, to),
        HandleKind.RoofHeight => Edits.Change(ObjectKind.Roof, [Id], "height", Ridge.Rise + (to[2] - Ridge.At)),
        HandleKind.ColumnPoint or HandleKind.BeamStart => Edits.MoveMemberEnd(Id, "start", to),
        HandleKind.BeamEnd => Edits.MoveMemberEnd(Id, "end", to),
        HandleKind.BeamStartArrow => Edits.StretchMember(Id, "start", to),
        HandleKind.BeamEndArrow or HandleKind.ColumnTop => Edits.StretchMember(Id, "end", to),
        HandleKind.FurniturePoint => Edits.Change(Wall, [Id], "position", Edits.Numbers(to)),
        HandleKind.StairPoint => Edits.MoveStairPoint(Id, OfPath.Number, to),
        HandleKind.RailingPoint => Edits.MoveRailingPoint(Id, OfPath.Number, to),
        HandleKind.SectionStart => Edits.MoveSectionEnd(Id, "start", to),
        HandleKind.SectionEnd => Edits.MoveSectionEnd(Id, "end", to),
        HandleKind.SectionDepth => Edits.MoveSectionDepth(Id, to),
        HandleKind.SectionTurn => Edits.ReverseSections([Id]),
        HandleKind.SectionJog => SectionEdits.MoveJog(Id, OfPath.Number, to),
        HandleKind.SectionStartText => SectionEdits.MoveText(Id, "start", to),
        HandleKind.SectionEndText => SectionEdits.MoveText(Id, "end", to),
        HandleKind.GuideStart => GuideEdits.MoveEnd(Id, "start", to),
        HandleKind.GuideEnd => GuideEdits.MoveEnd(Id, "end", to),
        HandleKind.GuideTop => GuideEdits.MoveTop(Id, to[2]),
        HandleKind.GuideBottom => GuideEdits.MoveBottom(Id, to[2]),
        _ => throw new InvalidOperationException(),
    };

    /// <summary>Where it is drawn and picked, in pixels: from and to for an arrow. Null when it is seen end on.</summary>
    public Line? OnScreen(RhinoViewport viewport)
    {
        Point2d at = viewport.WorldToClient(Place);
        if (Direction.IsZero)
        {
            return new Line(new Point3d(at.X, at.Y, 0), new Point3d(at.X, at.Y, 0));
        }
        if (!viewport.GetWorldToScreenScale(Place, out double pixels) || !(pixels > 0))
        {
            return null;
        }
        Vector2d way = viewport.WorldToClient(Place + (Direction * (50 / pixels))) - at;
        if (way.Length < 10 || !way.Unitize())
        {
            return null;
        }
        (Point2d from, Point2d to) = (at + (way * Away), at + (way * (Away + Length)));
        return new Line(new Point3d(from.X, from.Y, 0), new Point3d(to.X, to.Y, 0));
    }
}