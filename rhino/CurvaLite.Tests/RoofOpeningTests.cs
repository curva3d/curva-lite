using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.Model;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>An opening in the slope of a roof cuts the roof and goes where it goes (docs/behaviour/29): off at first.</summary>
public sealed class RoofOpeningTests : MembersTest
{
    private static readonly double Tan = Math.Tan(32.66 * Math.PI / 180);

    private static void GoIntoRoofs(string answer) => InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
    {
        w.Select("Standard");
        w.Type("roofs", answer);
    });

    private Guid Roof() => Make("_-Roof 0,0 10,6 _Enter", ObjectKind.Roof);

    /// <summary>A closed curve of 2 m along the eave by 1 m in plan, on the south slope of a hip roof.</summary>
    private static Guid CurveInTheSlope() => Closed(new(4, 1, Tan), new(6, 1, Tan), new(6, 2, 2 * Tan), new(4, 2, 2 * Tan));

    [Test]
    public void ACurveInTheSlopeGivesAnOpeningThatCutsTheRoofOnceItsStyleGoesIntoRoofs()
    {
        GoIntoRoofs("Yes");
        Guid roof = Roof();
        double whole = Volume(roof);
        Select(CurveInTheSlope());
        Guid opening = Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        Assert.That(Volume(roof), Is.LessThan(whole - 0.1));
        Assert.That(OnRhino.Get(() => ObjectRecord.Read((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(opening))!.Text), Does.Contain("\"roof\""));
        AssertRight();
    }

    [Test]
    public void TheOpeningGoesWithItsRoofAndIsGoneWithIt()
    {
        GoIntoRoofs("Yes");
        Guid roof = Roof();
        Select(CurveInTheSlope());
        Guid opening = Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        double cut = Volume(roof);
        Point3d at = Box(opening).Min;
        Select(roof);
        OneAction(() => Type("_Move 0,0 10,3,2"));
        Point3d now = Box(opening).Min;
        Assert.That((now.X - at.X, now.Y - at.Y, now.Z - at.Z), Is.EqualTo((10.0, 3.0, 2.0)).Within(1e-6));
        Assert.That(Volume(roof), Is.EqualTo(cut).Within(1e-6));
        Select(roof);
        OneAction(() => Type("_Delete"));
        Assert.That(Ids(ObjectKind.Opening), Is.Empty);
        Type("_Undo");
        Assert.That(Ids(ObjectKind.Opening), Is.EquivalentTo(new[] { opening }));
        AssertRight();
    }

    [Test]
    public void ACopyAndAMirrorImageOfARoofWithItsOpeningCutOnlyThemselves()
    {
        GoIntoRoofs("Yes");
        Guid roof = Roof();
        Select(CurveInTheSlope());
        Guid opening = Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
        double cut = Volume(roof);
        Select(roof, opening);
        OneAction(() => Type("_Copy 0,0 0,10 _Enter"));
        Assert.That(Ids(ObjectKind.Roof).Select(Volume), Is.All.EqualTo(cut).Within(1e-5));
        Select(Ids(ObjectKind.Roof).Concat(Ids(ObjectKind.Opening)).ToArray());
        OneAction(() => Type("_Mirror _Copy=_Yes 0,-5 10,-5"));
        Assert.That(Ids(ObjectKind.Roof), Has.Length.EqualTo(4));
        Assert.That(Ids(ObjectKind.Roof).Select(Volume), Is.All.EqualTo(cut).Within(1e-5));
        AssertRight();
    }

    [Test]
    public void AnOpeningInTheSlopeStaysFreeWhileItsStyleDoesNotGoIntoRoofs()
    {
        Guid roof = Roof();
        double whole = Volume(roof);
        Select(CurveInTheSlope());
        Type("_-Opening _FromCurves _Enter");
        Assert.That(Volume(roof), Is.EqualTo(whole).Within(1e-6));
    }

    /// <summary>Every solid of these objects is closed and valid.</summary>
    private static void AssertClosed(params Guid[] ids) => OnRhino.Do(() =>
    {
        foreach (Guid id in ids)
        {
            Rhino.DocObjects.InstanceObject block = (Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(id);
            Brep[] solids = [.. block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Brep>()];
            Assert.That(solids, Is.Not.Empty);
            Assert.That(solids.Select(b => (b.IsValid, b.IsSolid)), Is.All.EqualTo((true, true)));
        }
    });

    [Test]
    public void HolesThatReachTheEaveAHipOrTheRidgeLeaveAClosedRoof()
    {
        GoIntoRoofs("Yes");
        Guid roof = Roof();
        double whole = Volume(roof);
        Guid[] curves =
        [
            Closed(new(4, 0, 0), new(5, 0, 0), new(5, 1, Tan), new(4, 1, Tan)),
            Closed(new(1, 0.5, 0.5 * Tan), new(2, 0.5, 0.5 * Tan), new(2, 1.5, 1.5 * Tan), new(1, 1.5, Tan)),
            Closed(new(6, 2.5, 2.5 * Tan), new(7, 2.5, 2.5 * Tan), new(7, 3.5, 2.5 * Tan), new(6, 3.5, 2.5 * Tan)),
        ];
        foreach (Guid curve in curves)
        {
            double before = Volume(roof);
            Select(curve);
            Make("_-Opening _FromCurves _Enter", ObjectKind.Opening);
            Assert.That(Volume(roof), Is.LessThan(before - 0.01));
            AssertClosed(roof);
        }
        Assert.That(Volume(roof), Is.LessThan(whole));
    }

    [Test]
    public void AWindowInARoofShowsInAPlanAndASectionDrawing()
    {
        InWindow(ObjectKind.Window, draft => new WindowsDialog(Doc, draft), (w, _) =>
        {
            w.Select("One leaf");
            w.Type("roofs", "Yes");
        });
        Guid roof = Roof();
        Select(CurveInTheSlope());
        Guid window = Make("_-Window _FromCurves _Enter", ObjectKind.Window);
        AssertClosed(roof, window);
        Guid plan = Plan(-1, -1, 11, 7, 20, 0);
        Assert.That(Parts(plan, PartKind.Cut).Length + Parts(plan, PartKind.Beyond).Length, Is.GreaterThan(0));
        Make("_-SectionLine 5,-1 5,7 _Enter 8,3 A", ObjectKind.Section);
        Guid section = SectionOf("A", 20, -10);
        Assert.That(Parts(section, PartKind.Cut), Is.Not.Empty);
        SavePicture("window-in-roof-plan.png", Box(plan));
        SavePicture("window-in-roof-section.png", Box(section));
    }

    [Test]
    public void ADoorInARoofDrawsNoSwingAcrossThePlan()
    {
        InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft), (w, _) => w.Type("roofs", "Yes"));
        Roof();
        Select(Closed(new(4.5, 0.2, 0.2 * Tan), new(5.5, 0.2, 0.2 * Tan), new(5.5, 2.2, 2.2 * Tan), new(4.5, 2.2, 2.2 * Tan)));
        Guid door = Make("_-Door _FromCurves _Enter", ObjectKind.Door);
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Core.CutLines(1.2).Count(c => c.Id == door)), Is.Zero);
        AssertClosed(door);
        Guid plan = Plan(-1, -1, 11, 7, 20, 0);
        SavePicture("door-in-roof-plan.png", Box(plan));
    }
}
