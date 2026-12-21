using CurvaLite.Model;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>An opening that lies in a slab and cuts it (docs/behaviour/29): off at first, and then the slab takes the hole.</summary>
public sealed class SlabOpeningTests : MembersTest
{
    private const string Place = "_-Opening _Width=\"1 m\" _Height=\"3 m\" 5,5 6,5 _Enter";

    private static void GoIntoSlabs(string answer) => InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
    {
        w.Select("Standard");
        w.Type("slabs", answer);
    });

    [Test]
    public void AnOpeningPutOnASlabStandsFreeUntilItsStyleGoesIntoSlabs()
    {
        Guid slab = Slab(0, 0, 10, 10);
        Guid opening = Make(Place, ObjectKind.Opening);
        AssertVolume(slab, 100 * Thick);
        Assert.That(OnRhino.Get(() => ObjectRecord.Read((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(opening))!.Text), Does.Not.Contain("\"slab\""));
    }

    [Test]
    public void AnOpeningPutOnASlabCutsItAndTheSlabGivesTheHoleBackWhenItIsDeleted()
    {
        GoIntoSlabs("Yes");
        Guid slab = Slab(0, 0, 10, 10);
        Guid opening = default;
        OneAction(() => opening = Make(Place, ObjectKind.Opening));
        AssertVolume(slab, 97 * Thick);
        Select(opening);
        OneAction(() => Type("_Delete"));
        AssertVolume(slab, 100 * Thick);
        Type("_Undo");
        AssertVolume(slab, 97 * Thick);
        AssertRight();
    }

    [Test]
    public void TheOpeningGoesWhereItsSlabGoesAndTheHoleStaysInIt()
    {
        GoIntoSlabs("Yes");
        Guid slab = Slab(0, 0, 10, 10);
        Guid opening = Make(Place, ObjectKind.Opening);
        Point3d at = Box(opening).Min;
        Select(slab);
        OneAction(() => Type("_Move 0,0 10,3,2"));
        Point3d now = Box(opening).Min;
        Assert.That((now.X - at.X, now.Y - at.Y, now.Z - at.Z), Is.EqualTo((10.0, 3.0, 2.0)).Within(1e-6));
        AssertVolume(slab, 97 * Thick);
        AssertRight();
    }

    [Test]
    public void DeletingTheSlabDeletesItsOpening()
    {
        GoIntoSlabs("Yes");
        Guid slab = Slab(0, 0, 10, 10);
        Guid opening = Make(Place, ObjectKind.Opening);
        Select(slab);
        OneAction(() => Type("_Delete"));
        Assert.That(Ids(ObjectKind.Opening), Is.Empty);
        Type("_Undo");
        Assert.That(Ids(ObjectKind.Opening), Is.EquivalentTo(new[] { opening }));
        AssertRight();
    }

    [Test]
    public void ACurveOnASlabGivesAnOpeningInIt()
    {
        GoIntoSlabs("Yes");
        Guid slab = Slab(0, 0, 10, 10);
        Guid curve = Square(4, 4, 6, 5);
        Select(curve);
        Guid opening = Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        AssertVolume(slab, 98 * Thick);
        Assert.That(Box(opening).Min.X, Is.EqualTo(4).Within(1e-6));
    }

    /// <summary>The area of the slab in plan, from its volume and its thickness.</summary>
    private static double PlanArea(Guid slab)
    {
        BoundingBox box = Box(slab);
        return Volume(slab) / (box.Max.Z - box.Min.Z);
    }

    private (Guid Slab, Guid Opening) SlabWithOpening()
    {
        GoIntoSlabs("Yes");
        Guid slab = Slab(0, 0, 10, 10);
        Guid opening = Make(Place, ObjectKind.Opening);
        Select(slab, opening);
        return (slab, opening);
    }

    [Test]
    public void AMirroredSlabWithItsOpeningHasTheHoleAtTheMirrorImage()
    {
        (Guid slab, Guid opening) = SlabWithOpening();
        OneAction(() => Type("_Mirror 0,0 10,0"));
        BoundingBox hole = Box(opening);
        Assert.That((hole.Min.Y, hole.Max.Y), Is.EqualTo((-8.0, -5.0)).Within(1e-6));
        Assert.That(PlanArea(slab), Is.EqualTo(97).Within(1e-6));
        Type("_Undo");
        Assert.That(Box(opening).Min.Y, Is.EqualTo(5).Within(1e-6));
        Assert.That(PlanArea(slab), Is.EqualTo(97).Within(1e-6));
        AssertRight();
    }

    [Test]
    public void AMirroredSlabAloneTakesItsOpeningToTheMirrorImage()
    {
        (Guid slab, Guid opening) = SlabWithOpening();
        Select(slab);
        OneAction(() => Type("_Mirror 20,0 20,10"));
        BoundingBox hole = Box(opening);
        Assert.That((hole.Min.X, hole.Max.X, hole.Min.Y, hole.Max.Y), Is.EqualTo((34.5, 35.5, 5.0, 8.0)).Within(1e-6));
        Assert.That(PlanArea(slab), Is.EqualTo(97).Within(1e-6));
        AssertRight();
    }

    [Test]
    public void ACopyOfASlabWithItsOpeningCutsOnlyTheCopyAlsoOverTheOriginal()
    {
        (Guid slab, Guid opening) = SlabWithOpening();
        OneAction(() => Type("_Copy 0,0 0,3 _Enter"));
        Guid[] slabs = Ids(ObjectKind.Slab);
        Assert.That(slabs, Has.Length.EqualTo(2));
        Assert.That(slabs.Select(PlanArea), Is.All.EqualTo(97).Within(1e-6));
        Assert.That(Ids(ObjectKind.Opening), Has.Length.EqualTo(2));
        Type("_Undo");
        Assert.That(Ids(ObjectKind.Slab), Is.EquivalentTo(new[] { slab }));
        Assert.That(PlanArea(slab), Is.EqualTo(97).Within(1e-6));
        AssertRight();
    }

    [Test]
    public void AScaledSlabWithItsOpeningKeepsTheHoleInProportion()
    {
        (Guid slab, Guid opening) = SlabWithOpening();
        OneAction(() => Type("_Scale 0,0 2"));
        Assert.That(PlanArea(slab), Is.EqualTo(400 - 12).Within(1e-5));
        Select(slab, opening);
        OneAction(() => Type("_Scale1D 0,0 1,0 2,0"));
        Assert.That(PlanArea(slab), Is.EqualTo(800 - 24).Within(1e-5));
        AssertRight();
    }
}
