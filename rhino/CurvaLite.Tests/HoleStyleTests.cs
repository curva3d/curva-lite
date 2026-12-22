using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Door styles, opening styles, openings made from curves and arrays of openings (docs/behaviour/29, 24).</summary>
public sealed class HoleStyleTests : MembersTest
{
    [Test]
    public void AFileStartsWithOneDoorStyleAndOneOpeningStyle()
    {
        Assert.That(StyleNames(ObjectKind.Door), Is.EqualTo(new[] { "Hinged" }));
        Assert.That(StyleNames(ObjectKind.Opening), Is.EqualTo(new[] { "Standard" }));
        Type("_-DoorStyles");
        Assert.That(History, Does.Contain("Hinged"));
        Type("_-OpeningStyles");
        Assert.That(History, Does.Contain("Standard"));
    }

    [Test]
    public void DoorAndOpeningStylesHaveAnAttributesTab()
    {
        InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Hinged");
            Assert.That(w.Looks.Parts, Is.EqualTo(new[] { "Whole object", "Frame", "Stop", "Leaf", "Hardware" }));
            w.Looks.Choose("Leaf");
            w.Looks.Type("colour", "own");
            w.Looks.Type("colour_own", "#112233");
            Assert.That(w.Message, Is.Empty);
        });
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            Assert.That(w.Looks.Parts, Is.EqualTo(new[] { "Whole object" }));
        });
        Assert.That(OnRhino.Get(() => ((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0]).Attributes!.Parts!["Leaf"].Count), Is.GreaterThan(0));
    }

    private static string[] PartNames(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Select(o => o.Attributes.Name).Distinct().Order().ToArray());

    [Test]
    public void EachPartOfADoorStyleCanBeHiddenAndOnlyThatPartIsGone()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, _) =>
        {
            w.Select("Hinged");
            w.Type("handle", "Yes");
        });
        string[] all = ["Frame", "Hardware", "Leaf"];
        Assert.That(PartNames(door), Is.EqualTo(all), "the parts that there are");
        foreach (string part in all)
        {
            InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, _) =>
            {
                w.Select("Hinged");
                w.Looks.Choose(part);
                w.Looks.Type("visible", "hidden");
            });
            Assert.That(PartNames(door), Is.EqualTo(all.Where(p => p != part).ToArray()), $"{part} hidden");
            InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, _) =>
            {
                w.Select("Hinged");
                w.Looks.Choose(part);
                w.Looks.Type("visible", "by_parent");
            });
        }
    }

    [Test]
    public void AnOpeningMadeFromAnUprightTriangleCutsTheWall()
    {
        Guid wall = Wall(0, 0, 6, 0);
        double before = Volume(wall);
        OnRhino.Do(() =>
        {
            Polyline triangle = new([new(2, 0, 0.5), new(3, 0, 0.5), new(2.5, 0, 1.8), new(2, 0, 0.5)]);
            Guid curve = Doc.Objects.AddPolyline(triangle);
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(curve, true, false);
        });
        Type("_-Opening _FromCurves _Enter");
        Guid opening = Ids(ObjectKind.Opening).Single();
        Assert.That(Host(opening), Is.EqualTo(wall));
        // Half of 1 m x 1.3 m, through 0.3 m of wall.
        Assert.That(before - Volume(wall), Is.EqualTo(0.5 * 1.0 * 1.3 * 0.3).Within(1e-3));
    }

    [Test]
    public void OpeningArrayCopiesAlongTheWallInOneUndoStep()
    {
        Guid wall = Wall(0, 0, 8, 0);
        double full = Volume(wall);
        Guid opening = Opening(1, 0);
        double one = full - Volume(wall);
        Select(opening);
        OneAction(() => Type("_-OpeningArray 3 1 1,0 2.5,0 _Enter"));
        Assert.That(Ids(ObjectKind.Opening), Has.Length.EqualTo(3));
        Assert.That(Setting(Ids(ObjectKind.Opening)[0], "elevation"), Is.Not.Null);
        Assert.That(full - Volume(wall), Is.EqualTo(3 * one).Within(1e-3));
    }
}
