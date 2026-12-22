using CurvaLite.Model;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A door or window lies flat in a slab and cuts it, once its style goes into slabs (docs/behaviour/29).</summary>
public sealed class SlabDoorTests : MembersTest
{
    private static void GoIntoSlabs() => InWindow(ObjectKind.Window, draft => new WindowsDialog(Doc, draft), (w, _) =>
    {
        w.Select("One leaf");
        w.Type("slabs", "Yes");
    });

    /// <summary>A level closed curve of 1 by 2 m on the slab.</summary>
    private static Guid Curve() => Closed(new(4, 2, 0), new(5, 2, 0), new(5, 4, 0), new(4, 4, 0));

    [Test]
    public void ALevelCurveGivesAWindowThatLiesInTheSlabAndCutsIt()
    {
        GoIntoSlabs();
        Guid slab = Slab(0, 0, 10, 6);
        double whole = Volume(slab);
        Select(Curve());
        Guid window = Make("_-Window _FromCurves _Enter", ObjectKind.Window);
        Assert.That(Volume(slab), Is.LessThan(whole - 0.1));
        BoundingBox box = Box(window);
        Assert.That(box.Max.Z - box.Min.Z, Is.LessThan(1.0));
        AssertRight();
    }

    [Test]
    public void TheWindowGoesWithItsSlabAndIsGoneWithIt()
    {
        GoIntoSlabs();
        Guid slab = Slab(0, 0, 10, 6);
        Select(Curve());
        Guid window = Make("_-Window _FromCurves _Enter", ObjectKind.Window);
        double cut = Volume(slab);
        Point3d at = Box(window).Min;
        Select(slab);
        OneAction(() => Type("_Move 0,0 10,3,2"));
        Point3d now = Box(window).Min;
        Assert.That((now.X - at.X, now.Y - at.Y, now.Z - at.Z), Is.EqualTo((10.0, 3.0, 2.0)).Within(1e-6));
        Assert.That(Volume(slab), Is.EqualTo(cut).Within(1e-6));
        Select(slab);
        OneAction(() => Type("_Delete"));
        Assert.That(Ids(ObjectKind.Window), Is.Empty);
        Type("_Undo");
        Assert.That(Ids(ObjectKind.Window), Is.EquivalentTo(new[] { window }));
        AssertRight();
    }

    [Test]
    public void ADoorInASlabDrawsNoSwingAndTheHoleAtItsEdgeLeavesAClosedSlab()
    {
        InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft), (w, _) => w.Type("slabs", "Yes"));
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Type("slabs", "Yes");
        });
        Guid slab = Slab(0, 0, 10, 6);
        Select(Curve());
        Guid door = Make("_-Door _FromCurves _Enter", ObjectKind.Door);
        Select(Closed(new(9, 2, 0), new(10.5, 2, 0), new(10.5, 3, 0), new(9, 3, 0)));
        Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Core.CutLines(0.5).Count(c => c.Id == door)), Is.Zero);
        OnRhino.Do(() =>
        {
            foreach (Guid id in new[] { slab, door })
            {
                Rhino.DocObjects.InstanceObject block = (Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(id);
                Brep[] solids = [.. block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Brep>()];
                Assert.That(solids, Is.Not.Empty);
                Assert.That(solids.Select(b => (b.IsValid, b.IsSolid)), Is.All.EqualTo((true, true)));
            }
        });
        Guid plan = Plan(-1, -1, 11, 7, 20, 0);
        SavePicture("door-in-slab-plan.png", Box(plan));
        AssertRight();
    }
}
