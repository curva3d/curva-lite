using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>A plane that limits what a view shows.</summary>
/// <param name="Point">A point on it.</param>
/// <param name="Keeps">The direction to what stays.</param>
/// <param name="HasBorder">Whether something flat that lies in the plane stays.</param>
internal readonly record struct Limit(Point3d Point, Vector3d Keeps, bool HasBorder)
{
    /// <summary>How far the plane is along its direction.</summary>
    public double Place => Keeps * (Vector3d)Point;

    /// <summary>
    /// Whether a view looks at what the plane cuts. From the other side, the cut faces are behind the objects that they are
    /// of, such as those at the far limit of a live section.
    /// </summary>
    public bool IsFacing(RhinoViewport view)
    {
        Vector3d looks = view.IsParallelProjection ? view.CameraDirection : Point - view.CameraLocation;
        return looks.Unitize() && Keeps * looks > -RhinoMath.SqrtEpsilon;
    }
}

/// <summary>One piece of the space that a view shows: what is inside all of its limits.</summary>
internal sealed record Piece(Limit[] Limits)
{
    /// <summary>Whether all of an object is in it.</summary>
    public bool Fits(RhinoObject item) => Array.TrueForAll(Limits, l => IsAtLeast(SeenSpace.Reach(item, l.Keeps).Low, l.Place));

    /// <summary>
    /// The limits that cut an object, without those that are already in force. The others keep all of it, so a clip against
    /// them only costs time.
    /// </summary>
    public Limit[] Cutting(RhinoObject item, Limit[] done) => [.. Limits.Where(l =>
        Array.IndexOf(done, l) < 0 && !IsAtLeast(SeenSpace.Reach(item, l.Keeps).Low, l.Place))];

    /// <summary>
    /// Whether any of an object is in it, for more than its edge. Something flat belongs to the level that it lies on.
    /// </summary>
    public bool Has(RhinoObject item) => Array.TrueForAll(Limits, limit =>
    {
        (double low, double high) = SeenSpace.Reach(item, limit.Keeps);
        return !IsAtLeast(limit.Place, high) || (limit.HasBorder && IsAtLeast(low, limit.Place));
    });

    /// <summary>Where a line is in it, as parts of its length, or null when it is not.</summary>
    /// <param name="line">The line.</param>
    /// <param name="near">How far outside still counts.</param>
    public (double From, double To)? Along(Line line, double near = 0)
    {
        (double from, double to) = (0, 1);
        foreach (Limit limit in Limits)
        {
            double start = (limit.Keeps * (line.From - limit.Point)) + near;
            double rise = limit.Keeps * line.Direction;
            if (Math.Abs(rise) <= RhinoMath.ZeroTolerance * line.Length)
            {
                if (start < 0)
                {
                    return null;
                }
                continue;
            }
            double at = -start / rise;
            (from, to) = rise > 0 ? (Math.Max(from, at), to) : (from, Math.Min(to, at));
        }
        return from <= to ? (from, to) : null;
    }

    private static bool IsAtLeast(double a, double b) => a > b || LevelViews.IsSame(b, a);
}

/// <summary>
/// The part of the model that a view shows: between the heights that its levels and its cut leave, and inside its live
/// section.
/// </summary>
internal static class SeenSpace
{
    private const int Most = 100_000;

    /// <summary>How far objects reach in a direction. Rhino gives an object that changed another serial number.</summary>
    private static readonly Dictionary<(uint, Vector3d), (double Low, double High)> Reaches = [];

    static SeenSpace()
    {
        RhinoDoc.InstanceDefinitionTableEvent += (_, e) =>
        {
            // A definition that comes or goes changes no block that is there. Curva Lite makes new ones all the time.
            if (e.EventType is not (InstanceDefinitionTableEventType.Added or InstanceDefinitionTableEventType.Deleted))
            {
                Reaches.Clear();
                BlocksChanged?.Invoke();
            }
        };
        RhinoDoc.LayerTableEvent += (_, e) =>
        {
            // A part of an object can be on a layer of its own, which goes off without it.
            if (e.EventType == LayerTableEventType.Modified)
            {
                BlocksChanged?.Invoke();
            }
        };
    }

    /// <summary>When blocks can look different while Rhino still gives them the same serial number.</summary>
    public static event Action? BlocksChanged;

    /// <summary>The pieces that a view shows, from low to high. Null when it shows everything.</summary>
    public static Piece[]? In(RhinoDoc doc, RhinoViewport view)
    {
        // This is asked for each object when a view is drawn, so the answer is looked up once.
        (Band[]? bands, SeenPiece[]? places) = LevelViews.Look(doc, view);
        Limit[][]? section = SectionViews.PieceLimits(doc, view);
        if (places is not null)
        {
            // Boundaries of buildings: what is shown differs from place to place.
            return [.. places.SelectMany(p => (section ?? [[]]).Select(s => new Piece([.. Heights(new Band(p.Low, p.High)), .. Sides(p), .. s])))];
        }
        return bands is null && section is null
            ? null
            : [.. (bands ?? [new Band(null, null)]).SelectMany(b => (section ?? [[]]).Select(s => new Piece([.. Heights(b), .. s])))];
    }

    /// <summary>The pieces that show something of an object. Without any, the object is hidden.</summary>
    public static Piece[] Of(RhinoObject item, RhinoViewport view, Piece[] pieces) =>
        SectionViews.Hides(item, view) || PlanHidden.Hides(item, view) ? [] : [.. pieces.Where(p => p.Has(item))];

    /// <summary>Whether a view shows anything of an object.</summary>
    public static bool Shows(RhinoObject item, RhinoViewport view) =>
        item.Document is not { } doc || In(doc, view) is not { } pieces || Of(item, view, pieces).Length > 0;

    /// <summary>The walls that a door can go into: those that the active view shows.</summary>
    public static SeenWalls Walls(RhinoDoc doc)
    {
        if (doc.Views.ActiveView?.ActiveViewport is not { } view)
        {
            return SeenWalls.All;
        }
        // The core knows the heights of walls. What a section shows of them is only known here.
        Guid[] hidden = SectionViews.Live(doc, view) is null || Models.Find(doc) is not { } model ? []
            : [.. model.Objects.Values.Where(o => o.Kind == ObjectKind.Wall).Select(o => o.Record.Id)
                .Where(id => model.Block(id) is { } wall && !Shows(wall, view))];
        return new SeenWalls(LevelViews.Seen(doc), hidden);
    }

    /// <summary>Whether the pieces have different upright limits: a live section with jogs.</summary>
    public static bool IsJogged(Piece[] pieces) =>
        pieces.Length > 1 && pieces.Any(p => !p.Limits.Where(l => l.Keeps.Z == 0).SequenceEqual(pieces[0].Limits.Where(l => l.Keeps.Z == 0)));

    /// <summary>The limits around all pieces together. With jogs, only the upper and lower ones: each piece clips by itself.</summary>
    public static Limit[] Around(Piece[] pieces) => pieces.Length == 0 ? [] :
    [
        .. pieces[0].Limits.Where(l => l.Keeps.Z > 0 || (l.Keeps.Z == 0 && !IsJogged(pieces))),
        .. pieces[^1].Limits.Where(l => l.Keeps.Z < 0),
    ];

    /// <summary>How far an object reaches in a direction, from low to high.</summary>
    public static (double Low, double High) Reach(RhinoObject item, Vector3d way)
    {
        // The opposite direction has the same numbers.
        if (way.Z < 0 || (way.Z == 0 && (way.X < 0 || (way.X == 0 && way.Y < 0))))
        {
            (double low, double high) = Reach(item, -way);
            return (-high, -low);
        }
        if (!Reaches.TryGetValue((item.RuntimeSerialNumber, way), out (double, double) range))
        {
            if (Reaches.Count > Most)
            {
                Reaches.Clear();
            }
            BoundingBox box = way.Z > 0
                ? item.Geometry?.GetBoundingBox(true) ?? BoundingBox.Unset
                : item.Geometry?.GetBoundingBox(new Plane(Point3d.Origin, Vector3d.ZAxis, way)) ?? BoundingBox.Unset;
            range = !box.IsValid ? (double.NegativeInfinity, double.PositiveInfinity)
                : way.Z > 0 ? (box.Min.Z, box.Max.Z) : (box.Min.Y, box.Max.Y);
            Reaches[(item.RuntimeSerialNumber, way)] = range;
        }
        return range;
    }

    /// <summary>The edges of the plan that a piece keeps, as planes that stand upright.</summary>
    private static IEnumerable<Limit> Sides(SeenPiece piece) => piece.Sides.Select(s =>
    {
        // The core gives the direction as long as the edge. A limit needs one of length 1.
        Vector3d keeps = new(s.Keeps[0], s.Keeps[1], 0);
        keeps.Unitize();
        return new Limit(new Point3d(s.Point[0], s.Point[1], 0), keeps, true);
    });

    private static IEnumerable<Limit> Heights(Band band)
    {
        if (band.Low is { } low)
        {
            yield return new Limit(new Point3d(0, 0, low), Vector3d.ZAxis, true);
        }
        if (band.High is { } high)
        {
            yield return new Limit(new Point3d(0, 0, high), -Vector3d.ZAxis, false);
        }
    }
}
