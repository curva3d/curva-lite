using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Walls that join over only a part of their height, and files whose blocks show another shape.</summary>
public sealed class WallHeightTests : SlabsTest
{
    private static Brep[] Solids(Guid id) => OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects()
        .Select(o => o.Geometry).OfType<Brep>().ToArray());

    private Guid High(string options, string points) => Make($"_-Wall {options} {points} _Enter _Enter", ObjectKind.Wall);

    [Test]
    public void AHighWallIsOneSolidWithoutALineWhereTheLowOneEnds()
    {
        Guid high = High("_Height=3", "0,0 4,0");
        High("_Height=2", "4,0 4,3");
        Brep solid = Solids(high).Single();
        // The end goes in at an angle up to 2 m and is square above that: five outlines in plan and one step.
        Assert.That(solid.Faces.Count(f => Math.Abs(f.NormalAt(f.Domain(0).Mid, f.Domain(1).Mid).Y) > 0.999), Is.EqualTo(2));
        AssertVolume(high, 4 * 0.3 * 3);
    }

    [Test]
    public void ADoorCanPassTheHeightWhereAnotherWallEnds()
    {
        Guid high = High("_Height=3", "0,0 4,0");
        High("_Height=1", "2,0 2,-3");
        Door(1, 0);
        AssertVolume(high, ((4 * 3) - (0.7 * 2)) * 0.3);
        Assert.That(Solids(high), Has.Length.EqualTo(1));
    }

    [Test]
    public void ChangingTheLowWallIsOneStep()
    {
        Guid high = High("_Height=3", "0,0 4,0");
        Guid low = High("_Height=2", "4,0 4,3");
        OneAction(() => Edit(Edits.Change(ObjectKind.Wall, [low], "height", 3.0)));
        Assert.That(Solids(high).Single().Faces, Has.Count.EqualTo(6), "one mitre over the whole height");
    }

    /// <summary>The file has another shape for a wall than is made now, as after an improvement in how walls join.</summary>
    [Test]
    public void AFileWithOtherShapesGetsThoseOfNow()
    {
        Guid first = Wall(0, 0, 4, 0), corner = Wall(4, 0, 4, 3), other = Wall(10, 0, 13, 0);
        (string made, string old) = (File("shapes-new.3dm"), File("shapes-old.3dm"));
        Type($"_-Save {made} _Enter");
        string right = Shapes();
        using (File3dm plain = File3dm.Read(made))
        {
            Guid wrong = ((InstanceReferenceGeometry)plain.Objects.FindId(other).Geometry).ParentIdefId;
            File3dmObject item = plain.Objects.FindId(corner);
            ObjectAttributes attributes = item.Attributes.Duplicate();
            InstanceReferenceGeometry was = new(wrong, ((InstanceReferenceGeometry)item.Geometry).Xform);
            Assert.That(plain.Objects.Delete(corner), Is.True);
            Assert.That(plain.Objects.AddInstanceObject(was, attributes), Is.EqualTo(corner));
            Assert.That(plain.Write(old, 8), Is.True);
        }
        NewModel(UnitSystem.Meters);
        Open(old);
        AssertRight();
        Assert.That(Shapes(), Is.EqualTo(right));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.True, "there is something to save");
        Type("_Undo");
        Assert.That(Shapes(), Is.EqualTo(right), "there is nothing to undo");
        Assert.That(Exists(first), Is.True);
        NewModel(UnitSystem.Meters);
        Open(made);
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "a file of now stays as it is");
    }
}
