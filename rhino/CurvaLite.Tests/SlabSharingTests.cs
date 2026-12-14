using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Slabs in files, in other units, and going along with their level.</summary>
public sealed class SlabSharingTests : SlabsTest
{
    [Test]
    public void ASavedFileOpensTheSameAndCanStillBeEdited()
    {
        string file = File("slabs.3dm");
        Edit(Edits.AddStyle(new LayerStyle("Own", null, [new("Slab", 0.25, "core")]), ObjectKind.Slab));
        Guid slab = WithHole();
        Slab(10, 0, 14, 4, "_Style Own");
        Wall(0, 0, 6, 0);
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc, ObjectKind.Slab).Count), Is.EqualTo(2));
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc, ObjectKind.Slab).Count), Is.EqualTo(3));
        Select(slab);
        OneAction(() => Type("_Move 0,0 1,0"));
        OneAction(() => Type("_DragWallDoorPoint _Corner1 0,0"));
        AssertVolume(slab, (24 + 2 - 1) * Thick);
    }

    [Test]
    public void WithoutCurvaLiteASlabIsAnOrdinaryBlock()
    {
        string file = File("plain-slab.3dm");
        Guid slab = WithHole();
        Type($"_-Save {file} _Enter");
        // This reads the file with Rhino's file library, where no plug-in takes part.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(slab).Geometry;
        GeometryBase[] parts =
            [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i).Geometry)];
        Brep solid = parts.OfType<Brep>().Single();
        Assert.That(solid.IsSolid && solid.IsValid, Is.True);
        Assert.That(solid.GetVolume(), Is.EqualTo(23 * Thick).Within(1e-5));
        Assert.That(parts.OfType<Curve>().Count(c => c.IsClosed), Is.EqualTo(4), "two lines around the boundary and two in the hole");
        Assert.That(plain.AllLayers.FindIndex(plain.Objects.FindId(slab).Attributes.LayerIndex).Name, Is.EqualTo("Slabs"));
    }

    /// <summary>A file from before slabs has no slab styles. It opens as it is, and gets the starting ones with its first slab.</summary>
    [Test]
    public void AFileFromBeforeSlabsOpensAndTakesSlabs()
    {
        string file = File("before-slabs.3dm");
        Wall(0, 0, 4, 0);
        Door(1, 0);
        OnRhino.Do(() => Doc.Strings.Delete("CurvaLite", "SlabStyles"));
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(OnRhino.Get(() => (Doc.Modified, Doc.Strings.GetValue("CurvaLite", "SlabStyles"))), Is.EqualTo((false, (string?)null)));
        Guid slab = default;
        OneAction(() => slab = Slab(0, 0, 4, 3));
        AssertVolume(slab, 12 * Thick);
        AssertVolume(Ids(ObjectKind.Wall).Single(), FourMetreWall - DoorOpening);
    }

    /// <summary>A slab that a later version saved stays what it is.</summary>
    [Test]
    public void ASlabOfALaterVersionIsLeftAlone()
    {
        string now = File("slab-now.3dm"), file = File("slab-later.3dm");
        Guid slab = Slab(0, 0, 4, 3);
        Type($"_-Save {now} _Enter");
        using (File3dm later = File3dm.Read(now))
        {
            ObjectAttributes attributes = later.Objects.FindId(slab).Attributes;
            string text = attributes.GetUserString("CurvaLiteSlab");
            Assert.That(text, Does.Contain("\"version\":1"));
            attributes.SetUserString("CurvaLiteSlab", text.Replace("\"version\":1", "\"version\":99"));
            Assert.That(later.Write(file, 8), Is.True);
        }
        NewModel(UnitSystem.Meters);
        Open(file);
        OnRhino.WaitUntilIdle();
        Assert.That(Exists(slab), Is.True);
        AssertBox(slab, new(0, 0, -Thick), new(4, 3, 0));
        Assert.That(Record(slab).Text, Does.Contain("\"version\":99"));
    }

    [TestCase(UnitSystem.Meters, TestName = "ASlabCanBeImported")]
    [TestCase(UnitSystem.Millimeters, TestName = "ASlabInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"slab{unit}.3dm");
        Edit(Edits.AddStyle(new LayerStyle("Own", null, [new("Slab", 0.25, "core")]), ObjectKind.Slab),
            Edits.AddStyle(new LayerStyle("Not used", null, [new("Slab", 0.1, "core")]), ObjectKind.Slab));
        Guid slab = WithHole("_Style Own");
        Type($"_-Save {file} _Enter");
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Volume(slab) / Math.Pow(scale, 3), Is.EqualTo(23 * 0.25).Within(1e-5));
        string[] names = OnRhino.Get(() => StyleStore.Of(Doc, ObjectKind.Slab).Select(s => s.Name).ToArray());
        Assert.That(names, Is.EqualTo(new[] { Floor, Concrete, "Own" }), "only the style that came with a slab");
        Select(slab);
        OneAction(() => Type($"_Move 0,0 {Text(scale)},0"));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.Slab), Has.Length.EqualTo(2));
    }

    [TestCase(true, 1)]
    [TestCase(false, 1000)]
    public void AnotherUnitKeepsTheSizeOrTheNumbers(bool isScaled, double factor)
    {
        NewModel(UnitSystem.Millimeters);
        Guid slab = Slab(0, 0, 6000, 4000);
        Area("SlabSubtract", slab, Square(2000, 1000, 3000, 2000));
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Meters, isScaled));
        OnRhino.WaitUntilIdle();
        AssertRight();
        // Kept numbers make everything a thousand times larger, also its thickness.
        Assert.That(Volume(slab) / Math.Pow(factor, 3), Is.EqualTo(23 * Thick).Within(1e-5));
        Select(slab);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ASlabGoesAlongWithItsLevelWhenBothAreLinked(bool isLinked)
    {
        Guid upper = AddLevel(3);
        Guid ground = Slab(0, 0, 4, 3), above = Slab(0, 0, 4, 3, $"_Elevation 3 _LinkToLevel _{(isLinked ? "Yes" : "No")}");
        Guid low = Slab(10, 0, 14, 3, "_Elevation 3 _Alignment _Bottom _Style Concrete_200_mm");
        OneAction(() => OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Level");
            LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 3.5));
            Doc.EndUndoRecord(record);
        }));
        Assert.That(Box(ground).Max.Z, Is.EqualTo(0).Within(1e-6));
        Assert.That(Box(above).Max.Z, Is.EqualTo(isLinked ? 3.5 : 3).Within(1e-6));
        Assert.That(Box(low).Min.Z, Is.EqualTo(3.5).Within(1e-6));
        AssertVolume(above, 12 * Thick);
        // The level itself can be off too.
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "linked", false)));
        OnRhino.Do(() => LevelStore.Edit(Doc, LevelEdits.ChangeLevel(upper, "elevation", 4)));
        AssertRight();
        Assert.That(Box(low).Min.Z, Is.EqualTo(3.5).Within(1e-6));
    }
}
