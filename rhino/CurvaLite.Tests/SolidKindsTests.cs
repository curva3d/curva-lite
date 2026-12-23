using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Add, subtract and extract solids on each kind of object, one test for each.</summary>
public sealed class SolidKindsTests : GuidesTest
{
    private static Guid Box(double x0, double x1, double y0, double y1, double z0, double z1) => OnRhino.Get(() =>
        Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(x0, y0, z0, x1, y1, z1))));

    private static string Run(Guid id) => $"_SelID {id} _Enter";

    private static int Solids() => OnRhino.Get(() => Doc.Objects.Count(o => o.Geometry is Brep));

    /// <summary>
    /// Add a solid that sticks out above the object, subtract one that goes through it, and take both out again. Each
    /// is one step to undo, the volume follows, and the object stays the same kind of object.
    /// </summary>
    private void AddSubtractExtract(Guid id)
    {
        BoundingBox start = Box(id);
        double plain = Volume(id), middle = (start.Min.X + start.Max.X) / 2, w = start.Max.X - start.Min.X;
        double wide = start.Max.Y - start.Min.Y + 0.4;
        Guid up = Box(middle + (0.15 * w), middle + (0.45 * w), start.Min.Y - 0.2, start.Max.Y + 0.2, start.Min.Z, start.Max.Z + 0.5);
        OneAction(() => Type($"_-AddSolids {Run(id)} {Run(up)}"));
        Assert.That(Exists(up), Is.False, "it is part of the object now");
        Assert.That(Box(id).Max.Z, Is.EqualTo(start.Max.Z + 0.5).Within(1e-4));
        double added = Volume(id);
        Assert.That(added, Is.GreaterThan(plain + 1e-6));
        Guid through = Box(middle - (0.05 * w), middle + (0.05 * w), start.Min.Y - 0.2, start.Min.Y - 0.2 + wide, start.Min.Z - 0.2, start.Max.Z + 0.2);
        OneAction(() => Type($"_-SubtractSolids {Run(id)} {Run(through)}"));
        Assert.That(Volume(id), Is.LessThan(added - 1e-6));
        Assert.That(Solids(), Is.EqualTo(0));
        OneAction(() => Type($"_-ExtractSolids {Run(id)} _All"));
        Assert.That(Solids(), Is.EqualTo(2), "both are Rhino solids again");
        Assert.That(Volume(id), Is.EqualTo(plain).Within(1e-5));
        Assert.That(Exists(id), Is.True);
        AssertRight();
    }

    [Test]
    public void ASlabTakesAndGivesBackSolids() => AddSubtractExtract(Slab(0, 0, 4, 3));

    [Test]
    public void ARoofTakesAndGivesBackSolids() => AddSubtractExtract(Make("_-Roof _Type _Gable 0,0 4,3 _Enter", ObjectKind.Roof));

    [Test]
    public void AColumnTakesAndGivesBackSolids() => AddSubtractExtract(Column(1, 1));

    [Test]
    public void AStairTakesAndGivesBackSolids() => AddSubtractExtract(Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair));

    [Test]
    public void ARailingTakesAndGivesBackSolids() => AddSubtractExtract(Make("_-Railing 0,0 3,0 _Enter _Enter", ObjectKind.Railing));

    [Test]
    public void ABeamTakesAndGivesBackSolids() => AddSubtractExtract(Beam("0,0,3", "4,0,3"));

    [Test]
    public void ADoorTakesAndGivesBackSolids()
    {
        Wall(0, 0, 4, 0);
        AddSubtractExtract(Door(1, 0));
    }

    [Test]
    public void AnOpeningIsAHoleWithNoSolidSoAnAddedSolidIsLeftAsItIs()
    {
        Wall(0, 0, 4, 0);
        Guid opening = Opening(1, 0);
        BoundingBox start = Box(opening);
        Guid solid = Box(start.Min.X, start.Max.X, start.Min.Y - 0.2, start.Max.Y + 0.2, start.Min.Z, start.Max.Z + 0.5);
        Type($"_-AddSolids {Run(opening)} {Run(solid)}");
        Assert.That(History, Does.Contain("No solid touches an object, so nothing changed."), History);
        Assert.That(Exists(solid), Is.True, "the solid is not taken in");
        AssertRight();
    }

    [Test]
    public void AWindowTakesAndGivesBackSolids()
    {
        Wall(0, 0, 4, 0);
        AddSubtractExtract(Make("_-Window 2,0 2,1 _Enter", ObjectKind.Window));
    }

    [Test]
    public void ACurtainWallTakesAndGivesBackSolids() => AddSubtractExtract(Make("_-CurtainWall 0,0 4,0 _Enter", ObjectKind.CurtainWall));
}
