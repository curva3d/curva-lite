using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The edge cut of a sloped slab, as Properties chooses it: plumb, square, level, or by its style.</summary>
public sealed class SlopedEdgeTests : SlabsTest
{
    /// <summary>A slab from a sloped curve, with its top rising along x from one height to another.</summary>
    private Guid Sloped(double x1, double x2, double y1, double y2, double low, double high)
    {
        Guid curve = Closed(new(x1, y1, low), new(x2, y1, high), new(x2, y2, high), new(x1, y2, low));
        Type($"_-FloorSlab _FromCurves _SelID {curve} _Enter _Enter");
        OnRhino.Do(() => Doc.Objects.Delete(curve, true));
        return Ids(ObjectKind.Slab).Last();
    }

    [Test]
    public void TheEdgeCutOfASlopedSlabChangesItsVolumeAndByStyleIsPlumbForAPlumbStyle()
    {
        Guid slab = default;
        OneAction(() => slab = Sloped(0, 4, 0, 3, -0.5, 1.5));
        double plumb = Volume(slab);
        Set(slab, "slope_edge", JsonValue.Create("level")!);
        Assert.That(Volume(slab), Is.Not.EqualTo(plumb).Within(1e-6), "a level edge takes off wedges");
        Set(slab, "slope_edge", JsonValue.Create("style")!);
        Assert.That(Volume(slab), Is.EqualTo(plumb).Within(1e-6), "by style, and the style is plumb");
    }
}
