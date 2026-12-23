using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// Solids that have no symmetry, on objects that are mirrored twice, turned by 180 degrees twice and scaled: the solid must be
/// where the object's own shape says in the world, each time.
/// </summary>
public sealed class SolidMovesTests : GuidesTest
{
    private static string Run(Guid id) => $"_SelID {id} _Enter";

    /// <summary>An L that crosses the object and sticks out on one side and at one end, so that no mirror or turn leaves it as it was.</summary>
    private static Guid TheL(BoundingBox o)
    {
        double w = o.Max.X - o.Min.X, middle = (o.Min.X + o.Max.X) / 2;
        return OnRhino.Get(() =>
        {
            Brep stem = Brep.CreateFromBox(new BoundingBox(middle - (0.1 * w), o.Min.Y - 0.2, o.Min.Z, middle + (0.1 * w), o.Max.Y + 0.2, o.Max.Z + 0.5));
            Brep foot = Brep.CreateFromBox(new BoundingBox(middle - (0.1 * w), o.Max.Y, o.Min.Z, middle + (0.3 * w), o.Max.Y + 0.6, o.Max.Z + 0.5));
            Brep[] both = Brep.CreateBooleanUnion([stem, foot], 0.001);
            Assert.That(both, Has.Length.EqualTo(1));
            return Doc.Objects.AddBrep(both[0]);
        });
    }

    private Guid OnlyOne(ObjectKind kind)
    {
        Guid[] all = Ids(kind);
        Assert.That(all, Has.Length.EqualTo(1), $"one {kind} must be left");
        return all[0];
    }

    private static void AssertBoxIs(Guid id, BoundingBox expected, string when)
    {
        BoundingBox box = Box(id);
        Assert.That(box.Min.DistanceTo(expected.Min), Is.LessThan(1e-3), $"{when}: from {box.Min}, not {expected.Min}");
        Assert.That(box.Max.DistanceTo(expected.Max), Is.LessThan(1e-3), $"{when}: to {box.Max}, not {expected.Max}");
    }

    private void Moves(ObjectKind kind, Guid object_)
    {
        BoundingBox start = Box(object_);
        Type($"_-AddSolids {Run(object_)} {Run(TheL(start))}");
        BoundingBox first = Box(object_);
        double volume = Volume(object_);
        // Mirrored in x = 20, the numbers of x turn around it.
        Select(object_);
        Type("_-Mirror _Copy=No 20,-50 20,50");
        object_ = OnlyOne(kind);
        AssertBoxIs(object_, new BoundingBox(40 - first.Max.X, first.Min.Y, first.Min.Z, 40 - first.Min.X, first.Max.Y, first.Max.Z), "mirrored once");
        Assert.That(Volume(object_), Is.EqualTo(volume).Within(1e-4 * volume), "volume after one mirror");
        Select(object_);
        Type("_-Mirror _Copy=No 20,-50 20,50");
        object_ = OnlyOne(kind);
        AssertBoxIs(object_, first, "mirrored twice");
        Assert.That(Volume(object_), Is.EqualTo(volume).Within(1e-4 * volume), "volume after two mirrors");
        AssertRight();

        // Turned half way round a point, twice.
        Select(object_);
        Type("_-Rotate 2,0 180");
        AssertBoxIs(OnlyOne(kind), new BoundingBox(4 - first.Max.X, -first.Max.Y, first.Min.Z, 4 - first.Min.X, -first.Min.Y, first.Max.Z), "turned once");
        Select(OnlyOne(kind));
        Type("_-Rotate 2,0 180");
        AssertBoxIs(OnlyOne(kind), first, "turned twice");
        Assert.That(Volume(OnlyOne(kind)), Is.EqualTo(volume).Within(1e-4 * volume), "volume after two turns");
        AssertRight();
    }

    [Test]
    public void ALWallIsMirroredAndTurnedTwiceAndIsWhereItWas() => Moves(ObjectKind.Wall, Wall(0, 0, 4, 0));

    [Test]
    public void ALSlabIsMirroredAndTurnedTwiceAndIsWhereItWas() => Moves(ObjectKind.Slab, Slab(0, 0, 4, 3));

    [Test]
    public void ALStairIsMirroredAndTurnedTwiceAndIsWhereItWas() => Moves(ObjectKind.Stair, Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair));

    [Test]
    public void AWallWithAnLSolidIsScaledAndTheSolidKeepsItsSizeAndPlace()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(TheL(Box(wall)))}");
        BoundingBox first = Box(wall);
        Select(wall);
        Type("_-Scale 0,0,0 2");
        Guid scaled = OnlyOne(ObjectKind.Wall);
        BoundingBox box = Box(scaled);
        // A wall is scaled along its line and in height, and its thickness stays. A solid it carries is not scaled: it keeps its size
        // and its place measured from the start of the wall.
        TestContext.Out.WriteLine($"scaled by 2: {first.Min}-{first.Max} became {box.Min}-{box.Max}");
        Assert.That(box.Max.X, Is.EqualTo(2 * first.Max.X).Within(1e-3), "along the wall");
        Assert.That(box.Max.Y, Is.EqualTo(first.Max.Y).Within(1e-3), "the solid sticks out as far as it did");
        Assert.That(box.Max.Z, Is.EqualTo(2 * 2.7).Within(1e-3), "the wall is twice as high, and the solid is lower");
    }
}
