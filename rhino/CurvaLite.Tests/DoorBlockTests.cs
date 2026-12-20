using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Doors and openings drawn from blocks of the file, as docs/behaviour/29 says.</summary>
public sealed class DoorBlockTests : MembersTest
{
    [SetUp]
    public void MakeBlocks() => OnRhino.Do(() =>
    {
        Box box = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 0.9));
        Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin, [box.ToBrep()]);
    });

    private static Tracked Tracked(Guid id) => OnRhino.Get(() => Models.For(Doc).Get(id)!);

    [Test]
    public void ADoorStyleWithABlockDrawsItsDoorsFromItAndTheWallKeepsItsHole()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid door = Make($"_-Door {DoorSize} 2,0 2,1 _Enter", ObjectKind.Door);
        double with = Volume(wall);
        OneAction(() => OnRhino.Do(() =>
        {
            DoorStyle old = (DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0];
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(old.Name, old with { Blocks = new BlockSource("Chair", null) }, ObjectKind.Door));
        }));
        Assert.That(Volume(wall), Is.EqualTo(with).Within(1e-6));
        Assert.That(Tracked(door).Blocks!.Model, Is.EqualTo("Chair"));
        Assert.That(Box(door).Max.Z, Is.EqualTo(0.9).Within(1e-6));
    }

    [Test]
    public void ADoorWhoseBlockIsGoneIsDrawnPlain()
    {
        Wall(0, 0, 6, 0);
        Guid door = Make($"_-Door {DoorSize} 2,0 2,1 _Enter", ObjectKind.Door);
        OneAction(() => OnRhino.Do(() =>
        {
            DoorStyle old = (DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0];
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(old.Name, old with { Blocks = new BlockSource("Ghost", null) }, ObjectKind.Door));
        }));
        Assert.That(Tracked(door).Blocks!.Model, Is.EqualTo("Ghost"));
        Assert.That(OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(door)).InstanceDefinition.GetObjects().Any(o => o.Geometry is Brep)),
            Is.True, "its ordinary solid, not nothing");
        Assert.That(Box(door).Diagonal.Z, Is.GreaterThan(1));
    }

    [Test]
    public void TheDialogsOfDoorsAndOpeningsOfferTheBlocksOfTheFile()
    {
        InWindow(ObjectKind.Door, draft => new CurvaLite.UI.DoorsDialog(Doc, draft), (w, _) =>
        {
            w.Type("model_block", "Chair");
            Assert.That(w.Chosen!.Blocks?.Model, Is.EqualTo("Chair"));
        });
        InWindow(ObjectKind.Opening, draft => new CurvaLite.UI.OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Type("plan_block", "Chair");
            Assert.That(w.Chosen!.Blocks?.Plan, Is.EqualTo("Chair"));
        });
    }
}
