using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The side a door opens to and the side of its hinges: in 3D, plans, sections and drawings, and in older files.</summary>
public sealed class DoorSideTests : SlabsTest
{
    /// <summary>A door in a wall along x, hung one of the four ways. It is shut, as the other tests of this class look at the closed leaf (the doors of the tests start 50% open, which turns the leaf).</summary>
    private Guid Hung(double x, string opensTo, string hinge)
    {
        Guid door = Door(x, 0);
        Edit(Edits.Change(ObjectKind.Door, [door], "opens_to", opensTo), Edits.Change(ObjectKind.Door, [door], "hinge", hinge), Edits.Change(ObjectKind.Door, [door], "aperture", 0));
        AssertRight();
        return door;
    }

    /// <summary>The box of the leaf in the model.</summary>
    private static BoundingBox Leaf(Guid door) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(door);
        BoundingBox all = BoundingBox.Empty;
        foreach (RhinoObject part in block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == "Leaf"))
        {
            all.Union(part.Geometry.GetBoundingBox(block.InstanceXform));
        }
        return all;
    });

    /// <summary>The four doors look the same in both tables: +1 is the side of a higher y, or the hinges at a higher x.</summary>
    private static readonly (string OpensTo, string Hinge, int Out, int Along)[] Ways =
        [("left", "start", 1, -1), ("left", "end", 1, 1), ("right", "start", -1, -1), ("right", "end", -1, 1)];

    private double[] Places => [.. Ways.Select((_, i) => 1.0 + (2 * i))];

    private Guid[] AllWays()
    {
        Wall(0, 0, 8, 0);
        return [.. Ways.Zip(Places, (w, x) => Hung(x, w.OpensTo, w.Hinge))];
    }

    [Test]
    public void TheLeafIsOnTheSideItOpensToAndTheWallKeepsItsHoles()
    {
        Guid[] doors = AllWays();
        for (int i = 0; i < 4; i++)
        {
            Assert.That(Leaf(doors[i]).Center.Y * Ways[i].Out, Is.GreaterThan(0.02), $"{Ways[i]}");
        }
        AssertVolume(Ids(ObjectKind.Wall).Single(), (8 * 0.3 * 2.7) - (4 * DoorOpening));
        Assert.That(OnRhino.Get(() => doors.Select(d => ((InstanceObject)Doc.Objects.FindId(d)).InstanceDefinition.Name).Distinct().Count()),
            Is.EqualTo(3), "the last is the first turned round");
    }

    [Test]
    public void APlanDrawingShowsWhichWayEachDoorOpens()
    {
        Guid[] doors = AllWays();
        Guid plan = Plan(0, -2, 8, 2, 12, 0);
        for (int i = 0; i < 4; i++)
        {
            // As far as it can open, the leaf points straight out of the wall.
            // Where the leaf is depends on the style, so it is taken from the leaf in the model.
            BoundingBox leaf = Leaf(doors[i]);
            (double hinge, double up) = (Ways[i].Along > 0 ? leaf.Max.X : leaf.Min.X, 2 + (Ways[i].Out > 0 ? leaf.Max.Y : leaf.Min.Y));
            (double tip, double far) = (hinge, up + (0.3 * Ways[i].Out));
            Assert.That(HasLine(plan, PartKind.Symbol, tip, far), $"the leaf {Ways[i]}");
            Assert.That(HasLine(plan, PartKind.Symbol, tip, 4 - far), Is.False, $"not on the other side {Ways[i]}");
            Assert.That(HasLine(plan, PartKind.Symbol, (2 * Places[i]) - tip, far), Is.False, $"not from the other hinges {Ways[i]}");
        }
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        Edit(Edits.Change(ObjectKind.Door, [doors[0]], "opens_to", "right"));
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void DoorsLookRightInAPicture()
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES")))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        AllWays();
        Plan(0, -2, 8, 2, 12, 0);
        SavePicture("doors-four-ways-plan-drawing.png", new BoundingBox(11.5, 0.5, 0, 20.5, 3.5, 0), 1800, 600);
    }

    [Test]
    public void AFloorPlanShowsTheSwingOnTheChosenSide()
    {
        AllWays();
        double[] middles = OnRhino.Get(() => Models.Find(Doc)!.Core.CutLines(1.2)
            .Where(c => Models.Find(Doc)!.Get(c.Id)!.Kind == ObjectKind.Door)
            .OrderBy(c => c.Frame.Origin[0])
            .Select(c => c.Lines.SelectMany(l => l).Average(p => c.Frame.XAxis[0] * p[1])).ToArray());
        Assert.That(middles.Select(m => Math.Sign(m)), Is.EqualTo(Ways.Select(w => w.Out)));
    }

    /// <summary>How far a door can open is what a plan shows, also of a new one, which is closed.</summary>
    [Test]
    public void ANewDoorShowsHowFarItCanOpen()
    {
        Wall(0, 0, 4, 0);
        Guid door = Make("_-Door 2,0 2,1 _Enter", ObjectKind.Door);
        Assert.That(Setting(door, "aperture")!.GetValue<double>(), Is.Zero);
        double Out() => OnRhino.Get(() => Models.Find(Doc)!.Core.CutLines(1.2).Single(c => c.Id == door).Lines.SelectMany(l => l).Max(p => Math.Abs(p[1])));
        double quarter = Out();
        Assert.That(quarter, Is.GreaterThan(0.6), "a quarter circle");
        Edit(Edits.Change(ObjectKind.Door, [door], "aperture", 40));
        Assert.That(Out(), Is.EqualTo(quarter).Within(1e-9));
        Edit(Edits.Change(ObjectKind.Door, [door], "maximum_aperture", 25));
        Assert.That(Out(), Is.LessThan(quarter - 0.1));
    }

    /// <summary>A section across the wall, through the doors: the closed leaf is near the face on the side it opens to.</summary>
    [TestCase(1, 0.1)]
    [TestCase(2, -0.1)]
    public void ASectionShowsTheLeafOnTheSideItOpensTo(int way, double leaf)
    {
        Guid[] doors = AllWays();
        double x = Places[way];
        Line(x, -2, x, 2, x + 3, 0, "A");
        Guid drawn = SectionOf("A", 12, 0);
        // It looks to a higher x, so the left of the drawing is a higher y.
        double at = 2 - Leaf(doors[way]).Center.Y;
        Assert.That(Math.Sign(Leaf(doors[way]).Center.Y), Is.EqualTo(Math.Sign(leaf)), "on the side it opens to");
        Assert.That(IsFilled(drawn, at, 1), "the leaf");
        Assert.That(IsFilled(drawn, 4 - at, 1), Is.False, "not on the other side");
    }

    [TestCase(0, "_Start", "1")]
    [TestCase(1, "_End", "1")]
    [TestCase(2, "_Start", "-1")]
    [TestCase(3, "_End", "-1")]
    public void PlacingADoorReachesEveryWay(int way, string hinge, string side)
    {
        Wall(0, 0, 4, 0);
        Guid door = Make($"_-Door {DoorSize} _Hinge {hinge} 2,0 2,{side} _Enter", ObjectKind.Door);
        AssertRight();
        Assert.That(Setting(door, "hinge")!.GetValue<string>(), Is.EqualTo(Ways[way].Hinge));
        Assert.That(Setting(door, "opens_to")!.GetValue<string>(), Is.EqualTo(Ways[way].OpensTo));
        Assert.That(Leaf(door).Center.Y * Ways[way].Out, Is.GreaterThan(0.02));
    }

    [Test]
    public void DraggingTheOpeningSideMovesTheLeafAcross()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Assert.That(Leaf(door).Center.Y, Is.Positive);
        Select(door);
        OneAction(() => Type("_MoveObjectPoint _OpeningSide 2,-1"));
        Assert.That(Leaf(door).Center.Y, Is.Negative);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void ADoorIsDraggedByEachPointOfItsBase(int way)
    {
        Guid wall = Wall(0, 0, 8, 0), other = Wall(0, 5, 8, 5);
        Guid door = Hung(2, Ways[way].OpensTo, Ways[way].Hinge);
        double half = Setting(door, "width")!.GetValue<double>() / 2;
        Point3d[] Points() => OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Place).ToArray());
        Select(door);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()),
            Is.EqualTo(new[] { "BaseLeft", "BaseCentre", "BaseRight", "OpeningSide" }));
        Assert.That(Points().Take(3).Select(p => p.X), Is.EqualTo(new[] { 2 - half, 2, 2 + half }).Within(1e-9));
        Assert.That(Points().Take(3).Select(p => (p.Y, p.Z)), Is.All.EqualTo((0.0, 0.0)));
        Assert.That(Math.Sign(Points()[3].Y), Is.EqualTo(Ways[way].Out));
        foreach ((string point, int i) in new[] { ("BaseLeft", 0), ("BaseCentre", 1), ("BaseRight", 2) })
        {
            OneAction(() => Type($"_MoveObjectPoint _{point} 5,0.1"));
            Select(door);
            Assert.That(Points()[i].DistanceTo(new Point3d(5, 0, 0)), Is.LessThan(1e-9), point);
            AssertVolume(wall, (8 * 0.3 * 2.7) - DoorOpening);
            OneAction(() => Type($"_MoveObjectPoint _{point} 3,5.1"));
            Select(door);
            Assert.That(Points()[i].DistanceTo(new Point3d(3, 5, 0)), Is.LessThan(1e-9), point);
            Assert.That(Host(door), Is.EqualTo(other));
            AssertVolume(wall, 8 * 0.3 * 2.7);
            AssertVolume(other, (8 * 0.3 * 2.7) - DoorOpening);
            Assert.That(Math.Sign(Leaf(door).Center.Y - 5), Is.EqualTo(Ways[way].Out), "it opens to the same side");
            Assert.That(Setting(door, "hinge")!.GetValue<string>(), Is.EqualTo(Ways[way].Hinge));
        }
    }

    [Test]
    public void AMirroredDoorIsItsMirrorImage()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(1, 0);
        Guid plan = Plan(0, -2, 8, 2, 12, 0);
        Curve[] before = [.. Parts(plan, PartKind.Symbol).Cast<Curve>()];
        Select(wall, door);
        OneAction(() => Type("_Mirror _Copy=_No 4,0 4,1"));
        Select(plan);
        Type("_UpdateDrawings");
        foreach (Curve old in before)
        {
            Point3d middle = old.PointAtNormalizedLength(0.5);
            Assert.That(HasLine(plan, PartKind.Symbol, 8 - middle.X, middle.Y), $"the image of {middle}");
        }
        // Rhino remembers the option for the next test.
        Select(door);
        Type("_Mirror _Copy=_Yes 4,0 4,1");
    }

    /// <summary>Until saved version 3 the shape ignored the side and the hinges. Such doors get their right shape when the file opens.</summary>
    [Test]
    public void AnOlderFileShowsTheSideThatWasChosen()
    {
        Guid[] doors = AllWays();
        Guid wall = Ids(ObjectKind.Wall).Single();
        (string made, string old) = (File("doors-new.3dm"), File("doors-old.3dm"));
        Type($"_-Save {made} _Enter");
        string right = Shapes();
        using (File3dm plain = File3dm.Read(made))
        {
            Guid unflipped = ((InstanceReferenceGeometry)plain.Objects.FindId(doors[0]).Geometry).ParentIdefId;
            foreach (Guid id in doors.Append(wall))
            {
                File3dmObject item = plain.Objects.FindId(id);
                ObjectAttributes attributes = item.Attributes.Duplicate();
                string key = id == wall ? "CurvaLiteWall" : "CurvaLiteDoor";
                JsonObject record = JsonNode.Parse(attributes.GetUserString(key))!.AsObject();
                record["version"] = 1;
                attributes.SetUserString(key, record.ToJsonString());
                InstanceReferenceGeometry block = (InstanceReferenceGeometry)item.Geometry;
                InstanceReferenceGeometry was = new(id == wall ? block.ParentIdefId : unflipped, block.Xform);
                Assert.That(plain.Objects.Delete(id), Is.True);
                Assert.That(plain.Objects.AddInstanceObject(was, attributes), Is.EqualTo(id));
            }
            Assert.That(plain.Write(old, 8), Is.True);
        }
        for (int time = 0; time < 2; time++)
        {
            NewModel(UnitSystem.Meters);
            Open(old);
            AssertRight();
            Assert.That(doors.Select(d => Math.Sign(Leaf(d).Center.Y)), Is.EqualTo(Ways.Select(w => w.Out)));
            Assert.That(Shapes(), Is.EqualTo(right));
            Assert.That(OnRhino.Get(() => Doc.Modified), Is.True, "there is something to save");
            Type("_Undo");
            Assert.That(Shapes(), Is.EqualTo(right), "there is nothing to undo");
        }
        Select(doors[1]);
        OneAction(() => Type("_Move 3,0 3.1,0"));
        Type($"_-Save {made} _Enter");
        NewModel(UnitSystem.Meters);
        Open(made);
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "once saved, it is up to date");
    }
}
