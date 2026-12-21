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
        Rectangle3d outline = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5));
        Doc.InstanceDefinitions.Add("Chair plan", "", Point3d.Origin, [outline.ToNurbsCurve()]);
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

    private static void Use(ObjectKind kind, string? model, string? plan) => OnRhino.Do(() =>
    {
        IStyle old = StyleStore.AllOf(Doc, kind)[0];
        BlockSource blocks = new(model, plan);
        IStyle style = old is DoorStyle d ? d with { Blocks = blocks } : ((OpeningStyle)old) with { Blocks = blocks };
        Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(old.Name, style, kind));
    });

    [Test]
    public void TheBlocksThatCurvaLiteMadeAreNotOfferedAsBlocksOfTheUser()
    {
        Wall(0, 0, 6, 0);
        Make($"_-Door {DoorSize} 2,0 2,1 _Enter", ObjectKind.Door);
        string[] names = OnRhino.Get(() => BlockLibrary.Names(Doc));
        Assert.That(names, Does.Contain("Chair"));
        Assert.That(names, Has.None.Contain("Curva Lite"), "its own blocks, which change with the objects");
    }

    [Test]
    public void AFloorPlanShowsTheBlockForPlansOfADoorAndEveryOtherViewTheBlockForTheModel()
    {
        Wall(0, 0, 6, 0);
        Guid door = Make($"_-Door {DoorSize} 2,0 2,1 _Enter", ObjectKind.Door);
        Use(ObjectKind.Door, "Chair", "Chair plan");
        (int Parts, Point3d Place)? InView(string view) => OnRhino.Get(() =>
            CurvaLite.Display.PlanBlocks.For((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(door), View(view).ActiveViewport) is { } shown
                ? ((int Parts, Point3d Place)?)(shown.Parts.Length, shown.Place * Point3d.Origin) : null);
        Assert.That(InView("Top")?.Parts, Is.EqualTo(1));
        Assert.That(InView("Front"), Is.Null);
        Assert.That(InView("Perspective"), Is.Null);
    }

    [Test]
    public void APlanDrawingHasTheBlockForPlansOfADoor()
    {
        Wall(0, 0, 6, 0);
        Make($"_-Door {DoorSize} 2,0 2,1 _Enter", ObjectKind.Door);
        Use(ObjectKind.Door, "Chair", "Chair plan");
        Guid plan = Plan(-1, -3, 7, 3, 12, 0);
        string seen = string.Join("; ", Enum.GetValues<CurvaLite.Drawings.PartKind>().Select(k => $"{k}: " + string.Join(" ", Parts(plan, k).Select(p => p.GetType().Name + p.GetBoundingBox(true)))).Where(s => !s.EndsWith(": ")));
        bool hasBlock = Enum.GetValues<CurvaLite.Drawings.PartKind>().SelectMany(k => Parts(plan, k)).Select(p => p.GetBoundingBox(true))
            .Any(b => Math.Abs(b.Max.X - b.Min.X - 0.5) < 1e-3 && Math.Abs(b.Max.Y - b.Min.Y - 0.5) < 1e-3);
        Assert.That(hasBlock, Is.True, "the outline of the block for plans. " + seen);
    }

    [Test]
    public void AnOpeningCanBeDrawnFromABlockAndTheWallKeepsItsHole()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid opening = Make($"_-Opening {OpeningSize} 3,0 _Enter", ObjectKind.Opening);
        double with = Volume(wall);
        Use(ObjectKind.Opening, "Chair", null);
        Assert.That(Volume(wall), Is.EqualTo(with).Within(1e-6));
        Assert.That(Tracked(opening).Blocks!.Model, Is.EqualTo("Chair"));
        // The block is stretched to the size of the opening, not left at its own height of 0.9 m: the top is at 2.1 m.
        Assert.That(Box(opening).Max.Z, Is.EqualTo(2.1).Within(1e-6));
    }
}
