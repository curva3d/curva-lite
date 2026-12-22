using CurvaLite.Core;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>A solid that is cut and has a hatch.</summary>
/// <param name="Item">The object that it is a part of.</param>
/// <param name="Kind">What that is.</param>
/// <param name="IsFinish">Whether it is a layer of a wall that is no core.</param>
/// <param name="Look">Its hatch, or null when it has none.</param>
/// <param name="Material">The name of its material: parts without a hatch are equal when they have the same.</param>
/// <param name="Edges">Its edges, flat.</param>
internal sealed record HatchedPart(Guid Item, ObjectKind? Kind, bool IsFinish, CutLook? Look, string Material, Line[] Edges)
{
    public BoundingBox Box { get; } = new(Edges.SelectMany(e => new[] { e.From, e.To }));
}

/// <summary>
/// No line is between two objects that meet or go into each other and have the same hatch, as docs/behaviour/27 says. The lines between the
/// layers of one wall stay. Joints between walls of one style are found by <see cref="Joints"/>.
/// </summary>
/// <param name="all">All parts with a hatch in the plane.</param>
/// <param name="near">How far apart the same edge can be.</param>
internal sealed class SameHatch(HatchedPart[] all, double near)
{
    private static readonly ObjectKind[] Kinds = [ObjectKind.Wall, ObjectKind.Slab, ObjectKind.Roof, ObjectKind.Column, ObjectKind.Beam, ObjectKind.Stair];

    /// <summary>How far apart the same edge can be, in metres.</summary>
    private const double Near = 0.0005;

    private readonly ILookup<Guid, HatchedPart> own = all.Where(p => p.Kind is { } kind && Kinds.Contains(kind)).ToLookup(p => p.Item);

    /// <summary>For each part, the parts of other objects that it can lose its line to: those whose boxes touch it and that look the same.</summary>
    private readonly Dictionary<HatchedPart, HatchedPart[]> neighbours = Neighbours(all.Where(p => p.Kind is { } kind && Kinds.Contains(kind)).ToArray(), near);

    /// <summary>Whether an object has parts that can lose their lines.</summary>
    public bool Has(Guid item) => own.Contains(item);

    /// <summary>The rules for these parts.</summary>
    /// <param name="all">All parts with a hatch in the plane.</param>
    /// <param name="unit">How many of the document's units are in a metre.</param>
    public static SameHatch Of(HatchedPart[] all, double unit) => new(all, Near * unit);

    /// <summary>The parts with a hatch among the faces in one plane, or null when there are none.</summary>
    public static SameHatch? In((RhinoObject Item, CutFace Face)[] faces)
    {
        HatchedPart[] all = [.. faces.SelectMany(f => f.Face.Parts.Select(p => Part(p.Part, f.Item, p.Look, () => p.Edges))).OfType<HatchedPart>()];
        return all.Length == 0 ? null : Of(all, Units.Of(faces[0].Item.Document).Scale);
    }

    /// <summary>A part with a hatch, or null when it has none.</summary>
    public static HatchedPart? Part(RhinoObject part, RhinoObject item, CutLook? look, Func<Line[]> edges) => ObjectRecord.Read(item)?.Kind is { } kind && Kinds.Contains(kind)
        ? new HatchedPart(item.Id, kind, IsFinish(part, item), look is { Pattern: >= 0 } ? look : null, PartMaterials.NameOf(part, item), edges())
        : null;

    private static bool IsFinish(RhinoObject part, RhinoObject item) => StyleLooks.IsLayerPart(part.Attributes.Name)
        && int.TryParse(part.Attributes.Name.AsSpan("Layer ".Length), out int number)
        && ObjectRecord.Read(item) is { Kind: ObjectKind.Wall } wall && wall.Settings()["style"]?.GetValue<string>() is { } name
        && StyleStore.AllOf(item.Document, ObjectKind.Wall).FirstOrDefault(s => s.Name == name) is LayerStyle style
        && style.Layers.ElementAtOrDefault(number - 1) is { Kind: not "core" };

    /// <summary>What stays of the outline of an object. All lines are flat.</summary>
    public List<Line> Outside(Guid item, IEnumerable<Line> outline)
    {
        List<Line> left = [.. outline];
        foreach (HatchedPart part in own[item])
        {
            foreach (HatchedPart other in neighbours.GetValueOrDefault(part) ?? [])
            {
                left = [.. left.SelectMany(l => Outside(l, part, other))];
            }
        }
        return left;
    }

    /// <summary>The parts that can lose their lines to each other. Only parts whose boxes touch are tried, found by sweeping along x.</summary>
    /// <remarks>Parts are told apart as objects: two layers of one wall can have equal values.</remarks>
    private static Dictionary<HatchedPart, HatchedPart[]> Neighbours(HatchedPart[] parts, double near)
    {
        IEqualityComparer<HatchedPart> each = ReferenceEqualityComparer.Instance;
        HatchedPart[] sorted = [.. parts.OrderBy(p => p.Box.Min.X)];
        Dictionary<HatchedPart, List<HatchedPart>> found = parts.ToDictionary(p => p, _ => new List<HatchedPart>(), each);
        for (int i = 0; i < sorted.Length; i++)
        {
            for (int j = i + 1; j < sorted.Length && sorted[j].Box.Min.X <= sorted[i].Box.Max.X + near; j++)
            {
                if (Meet(sorted[i], sorted[j], near))
                {
                    found[sorted[i]].Add(sorted[j]);
                    found[sorted[j]].Add(sorted[i]);
                }
            }
        }
        return found.Where(f => f.Value.Count > 0).ToDictionary(f => f.Key, f => f.Value.ToArray(), each);
    }

    private static bool Meet(HatchedPart a, HatchedPart b, double near) => a.Item != b.Item && CanMeet(a, b) && IsSame(a, b)
        && a.Box.Min.Y <= b.Box.Max.Y + near && b.Box.Min.Y <= a.Box.Max.Y + near;

    /// <summary>
    /// Hatches that are equal, or no hatch and the same material, for parts of different kinds. One with a hatch and one without keep
    /// their line, and so do walls without a hatch: where they join, <see cref="Joints"/> decides.
    /// </summary>
    private static bool IsSame(HatchedPart a, HatchedPart b) => a.Look is null || b.Look is null
        ? a.Look is null && b.Look is null && a.Kind != b.Kind && a.Material == b.Material
        : CutLook.IsSame(a.Look, b.Look);

    /// <summary>
    /// Whether two parts have rules for their lines. Two objects of one kind have their own: only the cores of walls go on in each
    /// other. A stair has them with a slab only (docs/behaviour/27: from the help, not tried).
    /// </summary>
    private static bool CanMeet(HatchedPart a, HatchedPart b) => (a.Kind == ObjectKind.Stair || b.Kind == ObjectKind.Stair)
        ? a.Kind == ObjectKind.Slab || b.Kind == ObjectKind.Slab
        : a.Kind != b.Kind || (a.Kind == ObjectKind.Wall && !a.IsFinish && !b.IsFinish);

    private IEnumerable<Line> Outside(Line line, HatchedPart part, HatchedPart other)
    {
        double length = line.Length;
        if (length <= near)
        {
            return [line];
        }
        Vector3d way = line.Direction / length;
        Vector3d aside = new Vector3d(-way.Y, way.X, 0) * near * 2;
        // Where the line can go in or out: at each edge that it crosses, and at each corner beside it.
        double[] cuts = [.. part.Edges.Concat(other.Edges).SelectMany(e => Crossings(line, way, e)).Where(a => a > near && a < length - near).Order()];
        List<(double From, double To)> left = [];
        double from = 0;
        bool isWhole = true;
        foreach (double to in cuts.Append(length))
        {
            if (to - from <= near && to < length)
            {
                continue;
            }
            Point3d at = line.From + (way * (from + to) / 2);
            if (part.Edges.Any(e => e.DistanceTo(at, true) <= near) && IsWithin(at + aside) && IsWithin(at - aside)
                && (IsInside(at + aside, other.Edges) || IsInside(at - aside, other.Edges)))
            {
                isWhole = false;
            }
            else if (left.Count > 0 && left[^1].To >= from)
            {
                left[^1] = (left[^1].From, to);
            }
            else
            {
                left.Add((from, to));
            }
            from = to;
        }
        return isWhole ? [line] : left.Select(l => new Line(line.From + (way * l.From), line.From + (way * l.To)));

        bool IsWithin(Point3d p) => IsInside(p, part.Edges) || IsInside(p, other.Edges);
    }

    private IEnumerable<double> Crossings(Line line, Vector3d way, Line edge)
    {
        (Vector3d a, Vector3d b) = (edge.From - line.From, edge.To - line.From);
        (double left, double right) = (Across(a), Across(b));
        if (Math.Abs(left) <= near)
        {
            yield return a * way;
        }
        if (Math.Abs(right) <= near)
        {
            yield return b * way;
        }
        if (left < 0 != right < 0 && Math.Abs(left - right) > near)
        {
            double part = left / (left - right);
            yield return ((a * way) * (1 - part)) + ((b * way) * part);
        }

        double Across(Vector3d to) => (way.X * to.Y) - (way.Y * to.X);
    }

    private static bool IsInside(Point3d p, Line[] edges) => edges.Count(s =>
        s.FromY > p.Y != s.ToY > p.Y && p.X < s.FromX + ((p.Y - s.FromY) / (s.ToY - s.FromY) * (s.ToX - s.FromX))) % 2 == 1;
}
