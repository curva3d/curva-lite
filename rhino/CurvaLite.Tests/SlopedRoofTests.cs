using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Sloped slabs cut by roofs drawn over them (docs/behaviour/27 and 47): the roof and the slab share their space.</summary>
public sealed class SlopedRoofTests : SlabsTest
{
    /// <summary>A slab from a sloped curve, with its top rising along x from one height to another.</summary>
    private Guid Sloped(double x1, double x2, double y1, double y2, double low, double high)
    {
        Guid curve = Closed(new(x1, y1, low), new(x2, y1, high), new(x2, y2, high), new(x1, y2, low));
        Type($"_-FloorSlab _FromCurves _SelID {curve} _Enter _Enter");
        OnRhino.Do(() => Doc.Objects.Delete(curve, true));
        return Ids(ObjectKind.Slab).Last();
    }

    private Guid Roof(double x1, double y1, double x2, double y2, string options = "")
    {
        // Drawn without the full check, so that the volume is read before the check of the blocks runs.
        Guid[] before = Ids(ObjectKind.Roof);
        Type($"_-Roof {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter");
        return Ids(ObjectKind.Roof).Except(before).Single();
    }

    // The core's volume of the cut slab at each slope (the core gives these; a hand check of the slab's layers is not yet done).
    [TestCase(20.0, 3.3603342)]
    [TestCase(30.0, 3.3344753)]
    [TestCase(45.0, 3.3150097)]
    public void ARoofDrawnOverASlopedSlabLeavesTheSlabNoLargerAndTheRoofIsSolid(double slope, double coreVolume)
    {
        Guid slab = default;
        OneAction(() => slab = Sloped(0, 4, 0, 3, -0.5, 1.5));
        double before = Volume(slab);
        Guid roof = default;
        OneAction(() =>
        {
            roof = Roof(0, 0, 4, 3, $"_Slope {Text(slope)}");
            // The roof reaches this slab, so the block must show the cut: a stale block keeps the old volume.
            Assert.That(Volume(slab), Is.LessThan(before - 1e-6), "the block of the slab is not cut by the roof");
            Assert.That(Volume(slab), Is.EqualTo(coreVolume).Within(1e-3), "the block's volume is not the core's");
        });
        Assert.That(Volume(roof), Is.GreaterThan(0), "the roof is a solid");
        Assert.That(Volume(slab), Is.LessThanOrEqualTo(before + 1e-6), "the roof takes no more than its space from the slab");
    }
}
