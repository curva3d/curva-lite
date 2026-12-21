using Rhino.Geometry;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Walls and slabs that share space cut each other, layer by layer (docs/behaviour/27).</summary>
public sealed class CutTests : MembersTest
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
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView = View("Top");
            View("Top").ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, 0, 1), Vector3d.ZAxis));
        });
        OneAction(() => slab = Make("_-FloorSlab 0,-1 4,1 _Enter", ObjectKind.Slab));
        Assert.That(Box(slab).Max.Z, Is.EqualTo(1.0).Within(1e-6), "the top of the slab");
        TestContext.Out.WriteLine($"cuts: wall {Volume(wall)} slab {Volume(slab)}");
        // The core of the slab cuts 200 mm of the three finish layers of the wall: 10, 120 and 20 mm.
        AssertVolume(wall, whole - 4 * 0.2 * (0.01 + 0.12 + 0.02));
        // The core of the wall cuts the slab where it stands: 200 mm wide, over the whole thickness.
        AssertVolume(slab, 4 * 2 * 0.29 - 4 * 0.2 * 0.29);
    }

    [Test]
    public void AColumnTakesItsSpaceFromTheWholeWall()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        double whole = Volume(wall);
        Guid column = default;
        OneAction(() => column = Column(2, 0));
        double column_volume = Volume(column);
        double left = Volume(wall);
        // The column goes through the wall, so the wall loses what the two share, at most the column itself.
        Assert.That(left, Is.LessThan(whole - 0.01).And.GreaterThan(whole - column_volume - 1e-6));
        Assert.That(Volume(column), Is.EqualTo(column_volume).Within(1e-9), "the column stays whole");
        Select(column);
        OneAction(() => Type("_Delete"));
        AssertVolume(wall, whole);
    }
}
