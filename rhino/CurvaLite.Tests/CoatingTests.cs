using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using CurvaLite.Display;
using CurvaLite.Drawings;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The coating of a column: a part of its own, switched on in the column style and off in all others.</summary>
public sealed class CoatingTests : MembersTest
{
    private static string[] PartNames(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Select(o => o.Attributes.Name).Distinct().Order().ToArray());

    [Test]
    public void ACoatingIsOffAtFirstAndSwitchedOnItGrowsTheColumnBy20MillimetresAllRound()
    {
        Guid column = Column(0, 0);
        AssertBox(column, new(-0.15, -0.15, 0), new(0.15, 0.15, 3));
        Assert.That(PartNames(column), Is.EqualTo(new[] { "Column" }));
        OneAction(() => InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.Type("coating", "Yes");
        }));
        Assert.That(PartNames(column), Is.EqualTo(new[] { "Coating", "Column" }));
        AssertBox(column, new(-0.17, -0.17, 0), new(0.17, 0.17, 3));
    }

    [Test]
    public void TheCoatingHasLooksOfItsOwnAndCanBeHidden()
    {
        Guid column = Column(0, 0);
        InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.Type("coating", "Yes");
        });
        OneAction(() => InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            Assert.That(w.Looks.Parts, Does.Contain("Coating"));
            w.Looks.Choose("Coating");
            w.Looks.Type("visible", "hidden");
        }));
        Assert.That(PartNames(column), Is.EqualTo(new[] { "Column" }));
    }

    [Test]
    public void AThicknessOfItsOwnChangesTheRing()
    {
        Guid column = Column(0, 0);
        OneAction(() => InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.Type("coating", "Yes");
            w.Type("coating_thickness", "50 mm");
        }));
        AssertBox(column, new(-0.2, -0.2, 0), new(0.2, 0.2, 3));
    }

    [Test]
    public void InAPlanTheCoatingIsARingWithItsOwnSectionStyle()
    {
        Guid column = Column(0, 0);
        InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.Type("coating", "Yes");
            w.Looks.Choose("Coating");
            w.Looks.Type("section_style", "own");
            w.Looks.Type("pattern", "Hatch1");
        });
        Limit inPlan = new(new Point3d(0, 0, 1.4), -Vector3d.ZAxis, false);
        var parts = OnRhino.Get(() => CutFaces.Of([Doc.Objects.FindId(column)], inPlan).Single().Face.Parts.ToArray());
        Assert.That(parts, Has.Length.EqualTo(2), "the column and the ring");
        double[] areas = OnRhino.Get(() => parts.Select(p => p.Fills.Sum(m => AreaMassProperties.Compute(m).Area)).Order().ToArray());
        Assert.That(areas[0], Is.EqualTo(0.34 * 0.34 - 0.3 * 0.3).Within(1e-6), "a ring of 20 mm");
        Assert.That(areas[1], Is.EqualTo(0.3 * 0.3).Within(1e-6));
        string?[] looks = OnRhino.Get(() => parts.Select(p => p.Look?.Key(Doc).Split(' ')[0]).ToArray());
        Assert.That(looks.Count(k => k == "Hatch1"), Is.EqualTo(1), "only the ring has the hatch");
    }

    [Test]
    public void AColumnOfIProfileTakesACoatingToo()
    {
        Guid column = Column(0, 0);
        OneAction(() => InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.ChooseKind("i_section");
            w.ChooseMaterial("steel");
            w.Type("coating", "Yes");
            Assert.That(w.Message, Is.Empty);
        }));
        Assert.That(PartNames(column), Is.EqualTo(new[] { "Coating", "Column" }));
        AssertBox(column, new(-0.17, -0.17, 0), new(0.17, 0.17, 3));
    }

    [Test]
    public void InASectionDrawingTheCoatingHasItsOwnHatchAndTheColumnHasNone()
    {
        Guid column = Column(0, 0);
        Line(0, -3, 0, 3, 5, 0, "A");
        Guid before = SectionOf("A", 10, 0);
        Assert.That(Parts(before, PartKind.Hatch), Is.Empty, "no hatch without the coating");
        InWindow(ObjectKind.Column, (w, _) =>
        {
            w.Select(ColumnStyle);
            w.Type("coating", "Yes");
            w.Type("coating_thickness", "0.1");
            w.Looks.Choose("Coating");
            w.Looks.Type("section_style", "own");
            w.Looks.Type("pattern", "Hatch1");
            w.Looks.Type("pattern_scale", "0.02");
        });
        Guid after = SectionOf("A", 20, 0);
        Assert.That(Parts(after, PartKind.Hatch).Length, Is.GreaterThan(3), "the ring is hatched");
        Assert.That(column, Is.Not.EqualTo(Guid.Empty));
    }
}
