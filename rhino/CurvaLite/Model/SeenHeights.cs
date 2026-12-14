using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>Whether a view shows an object, from how low and how high it is.</summary>
internal static class SeenHeights
{
    /// <summary>How low and how high objects are. Rhino gives an object that changed another serial number.</summary>
    private static readonly Dictionary<uint, (double Low, double High)> Heights = [];

    static SeenHeights() => RhinoDoc.InstanceDefinitionTableEvent += (_, _) => Heights.Clear();

    /// <summary>The heights that a view shows and that an object is in. Without any, the object is hidden.</summary>
    public static Band[] Of(RhinoObject item, Band[] bands)
    {
        (double low, double high) = HeightsOf(item);
        return [.. bands.Where(b => IsIn(b, low, high))];
    }

    /// <summary>Whether all of an object is in a band.</summary>
    public static bool Fits(RhinoObject item, Band band)
    {
        (double low, double high) = HeightsOf(item);
        return IsAbove(low, band.Low) && IsBelow(high, band.High);
    }

    /// <summary>
    /// Whether something between these heights is in a band, for more than its edge. Something flat belongs to the level
    /// that it lies on.
    /// </summary>
    private static bool IsIn(Band band, double low, double high) =>
        !(band.High is { } top && IsAbove(low, top)) && (!(band.Low is { } bottom && IsBelow(high, bottom)) || IsAbove(low, band.Low));

    private static bool IsAbove(double z, double? limit) => limit is not { } l || z > l || LevelViews.IsSame(l, z);

    private static bool IsBelow(double z, double? limit) => limit is not { } l || z < l || LevelViews.IsSame(l, z);

    private static (double Low, double High) HeightsOf(RhinoObject item)
    {
        if (!Heights.TryGetValue(item.RuntimeSerialNumber, out (double, double) range))
        {
            BoundingBox box = item.Geometry?.GetBoundingBox(true) ?? BoundingBox.Unset;
            range = box.IsValid ? (box.Min.Z, box.Max.Z) : (double.NegativeInfinity, double.PositiveInfinity);
            Heights[item.RuntimeSerialNumber] = range;
        }
        return range;
    }
}
