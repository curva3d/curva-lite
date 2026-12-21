using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Walls and slabs that share space cut each other, layer by layer (docs/behaviour/27).</summary>
public sealed class CutTests : RhinoTest
{
    private const string Outside = "Outside wall 350 mm";

    [Test]
    public void AWallAndASlabThatCrossTakeTheirSpaceFromEachOtherByLayer()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo(Outside));
        double whole = 4 * 0.35 * 2.7;
        AssertVolume(wall, whole);
        Guid slab = default;
        // The top of the slab is at 1 m: a core of 200 mm below 30 mm and 60 mm of finish layers.
        OneAction(() => slab = Make("_-FloorSlab 0,-1,1 4,1,1 _Enter", ObjectKind.Slab));
        // The core of the slab cuts 200 mm of the three finish layers of the wall: 10, 120 and 20 mm.
        AssertVolume(wall, whole - 4 * 0.2 * (0.01 + 0.12 + 0.02));
        // The core of the wall cuts the slab where it stands: 200 mm wide, over the whole thickness.
        AssertVolume(slab, 4 * 2 * 0.29 - 4 * 0.2 * 0.29);
    }
}
