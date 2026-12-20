using System.Text.Json.Nodes;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Add, subtract and extract solids, interferences, and walls made from solids.</summary>
public sealed class SolidsTests : GuidesTest
{
    /// <summary>A box in the model. It crosses a wall along x from 0 to 4 at x 1 to 2.</summary>
    private static Guid Box(double x0, double x1, double y0, double y1, double z0, double z1) => OnRhino.Get(() =>
        Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(x0, y0, z0, x1, y1, z1))));

    private static Guid Crossing(double height) => Box(1, 2, -1, 1, 0, height);

    private static string Run(Guid object_) => $"_SelID {object_} _Enter";

    private static double Measured(Guid id) =>
        System.Text.Json.JsonDocument.Parse(Record(id).Text).RootElement.GetProperty("solids").GetProperty("measured").GetDouble();

    [Test]
    public void AddedSolidsAreJoinedToTheWallInPlanAndInVolume()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = Crossing(3);
        OneAction(() => Type($"_-AddSolids {Run(wall)} {Run(box)}"));
        // The wall and the box share 1 x 0.3 x 2.7.
        double expected = FourMetreWall + 6 - (0.3 * 2.7);
        AssertVolume(wall, expected);
        Assert.That(Exists(box), Is.False, "the solid is part of the wall now");
        Assert.That(Measured(wall), Is.EqualTo(expected).Within(1e-5), "the volume that tags and tables show");
        AssertBox(wall, new Point3d(0, -1, 0), new Point3d(4, 1, 3));
    }

    [Test]
    public void SubtractedSolidsAreTakenOutOfTheWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = Crossing(2);
        OneAction(() => Type($"_-SubtractSolids {Run(wall)} {Run(box)}"));
        AssertVolume(wall, FourMetreWall - (0.3 * 2));
        Assert.That(Exists(box), Is.False);
    }

    [Test]
    public void ASolidThatDoesNotTouchTheObjectIsLeftAlone()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid far = Box(10, 11, 10, 11, 0, 1);
        Type($"_-AddSolids {Run(wall)} {Run(far)}");
        Assert.That(Exists(far), Is.True);
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void ExtractedSolidsAreRhinoSolidsAgainWhereTheyWere()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = Crossing(3);
        Type($"_-AddSolids {Run(wall)} {Run(box)}");
        Guid[] before = OnRhino.Get(() => Doc.Objects.Where(o => o.Geometry is Brep).Select(o => o.Id).ToArray());
        OneAction(() => Type($"_-ExtractSolids {Run(wall)}"));
        AssertVolume(wall, FourMetreWall);
        Guid[] back = OnRhino.Get(() => Doc.Objects.Where(o => o.Geometry is Brep && !before.Contains(o.Id)).Select(o => o.Id).ToArray());
        Assert.That(back, Has.Length.EqualTo(1));
        AssertBox(back[0], new Point3d(1, -1, 0), new Point3d(2, 1, 3));
    }

    [Test]
    public void ASolidThatIsAddedMovesWithTheWall()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(Crossing(3))}");
        Select(wall);
        Type("_-Move 0,0,0 0,5,0");
        AssertBox(wall, new Point3d(0, 4, 0), new Point3d(4, 6, 3));
        AssertVolume(wall, FourMetreWall + 6 - (0.3 * 2.7));
    }

    [Test]
    public void ACutterThatMovesCutsElsewhereAndWhenItIsDeletedTheHoleStays()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = Crossing(3);
        OneAction(() => Type($"_-AddInterferences {Run(wall)} {Run(box)}"));
        AssertVolume(wall, FourMetreWall - (0.3 * 2.7));
        Assert.That(Exists(box), Is.True, "a cutter stays where and what it is");
        Select(box);
        Type("_-Move 0,0,0 2.5,0,0");
        // Only half a metre of it is still in the wall.
        AssertVolume(wall, FourMetreWall - (0.5 * 0.3 * 2.7));
        Select(box);
        Type("_Delete");
        AssertVolume(wall, FourMetreWall - (0.5 * 0.3 * 2.7));
        Type($"_-RemoveInterferences {Run(wall)} _All");
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void AnObjectOfCurvaLiteCanCutAnother()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid column = Make("_-Column 3.9,0 _Enter _Enter", ObjectKind.Column);
        OneAction(() => Type($"_-AddInterferences {Run(wall)} {Run(column)}"));
        Assert.That(Volume(wall), Is.LessThanOrEqualTo(FourMetreWall + 1e-9));
        Assert.That(Record(wall).Text, Does.Contain("\"interfere\"").And.Contain(column.ToString()));
        Assert.That(Exists(column), Is.True);
    }

    [Test]
    public void TheSolidsStayAfterSavingAndOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(Crossing(3))}");
        string file = Path.Combine(Path.GetTempPath(), $"solids-{Guid.NewGuid():N}.3dm");
        try
        {
            Type($"_-SaveAs \"{file}\"");
            Assert.That(System.IO.File.Exists(file), Is.True);
            NewModel(UnitSystem.Meters);
            OnRhino.Do(() =>
            {
                Doc.Modified = false;
                Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
            });
            AssertRight();
            AssertVolume(wall, FourMetreWall + 6 - (0.3 * 2.7));
        }
        finally
        {
            try
            {
                System.IO.File.Delete(file);
            }
            catch (IOException)
            {
                // Rhino still holds the file it opened.
            }
        }
    }

    [Test]
    public void ASolidBecomesAWallThatADoorCuts()
    {
        Guid solid = Box(0, 4, -0.1, 0.1, 0, 2);
        Guid line = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        OneAction(() => Type($"_-WallFromSolid {Run(solid)} {Run(line)}"));
        Guid wall = Ids(ObjectKind.Wall).Single();
        Assert.That(Exists(solid), Is.False);
        AssertVolume(wall, 4 * 0.2 * 2);
        Assert.That(Exists(line), Is.True, "the curve stays");
        Type($"_-Door {DoorSize} 2,0 2,1 _Enter");
        Guid door = Ids(ObjectKind.Door).Single();
        Assert.That(Host(door), Is.EqualTo(wall));
        AssertVolume(wall, (4 * 0.2 * 2) - (0.7 * 2 * 0.2));
    }

    [Test]
    public void AWallTakesTheShapeOfASolidAndKeepsItsLineForItsDoors()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid solid = Box(0, 4, -0.5, 0.5, 0, 1);
        OneAction(() => Type($"_-WallSetCustomSolid _SelID {wall} {Run(solid)}"));
        AssertVolume(wall, 4 * 1 * 1);
        Assert.That(Exists(solid), Is.False);
        Type($"_-Door {DoorSize} 2,0 2,1 _Enter");
        Assert.That(Host(Ids(ObjectKind.Door).Single()), Is.EqualTo(wall));
    }
    private const string Outside = "Outside wall 350 mm", Render = "Walls::Render";

    private static (string Name, ObjectAttributes Look, double Volume)[] Parts(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Where(o => o.Geometry is Brep)
            .Select(o => (o.Attributes.Name, o.Attributes.Duplicate(), VolumeMassProperties.Compute((Brep)o.Geometry).Volume)).ToArray());

    /// <summary>A wall whose last layer is on a layer of its own, so that it is made of a solid for each layer.</summary>
    private Guid LayeredWall()
    {
        Guid wall = Make($"_-Wall _Style {Outside.Replace(' ', '_')} 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        InWindow(ObjectKind.Wall, draft => new StylesDialog(Doc, draft), (window, _) =>
        {
            window.Select(Outside);
            window.Looks.Choose("Layer 4");
            window.Looks.Type("layer", "own");
            window.Looks.Type("layer_own", Render);
        });
        Assert.That(Parts(wall).Select(p => p.Name), Is.EqualTo(new[] { "Layer 1", "Layer 2", "Layer 3", "Layer 4" }));
        return wall;
    }

    [Test]
    public void AHoleGoesThroughEveryLayerOfAWallAndWhatIsAddedLooksLikeTheWall()
    {
        Guid wall = LayeredWall();
        (string Name, ObjectAttributes Look, double Volume)[] before = Parts(wall);
        Guid hole = Crossing(2);
        OneAction(() => Type($"_-SubtractSolids {Run(wall)} {Run(hole)}"));
        foreach ((string name, _, double volume) in Parts(wall).Where(p => p.Name.StartsWith("Layer")))
        {
            Assert.That(volume, Is.LessThan(before.Single(b => b.Name == name).Volume - 1e-6), $"{name} has a hole");
        }
        Guid sticking = Box(2.5, 3, -1, 1, 0, 3.5);
        OneAction(() => Type($"_-AddSolids {Run(wall)} {Run(sticking)}"));
        (string Name, ObjectAttributes Look, double Volume)[] now = Parts(wall);
        Assert.That(now.Select(p => p.Name), Does.Contain("Added"));
        ObjectAttributes added = now.First(p => p.Name == "Added").Look, own = now.First(p => p.Name == "Layer 2").Look;
        Assert.That((added.MaterialSource, added.ColorSource), Is.EqualTo((own.MaterialSource, own.ColorSource)), "it looks like the wall");
        Assert.That(OnRhino.Get(() => Doc.Layers[added.LayerIndex].FullPath), Is.EqualTo("Walls"));
        Guid cutter = Box(3.2, 3.4, -1, 1, 0, 3);
        OneAction(() => Type($"_-AddInterferences {Run(wall)} {Run(cutter)}"));
        foreach ((string name, _, double volume) in Parts(wall).Where(p => p.Name.StartsWith("Layer")))
        {
            Assert.That(volume, Is.LessThan(now.Single(b => b.Name == name).Volume - 1e-6), $"{name} has the interference");
        }
    }

    [Test]
    public void ControlPointInTheMiddleOfASolidMovesIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(Box(1, 2, -1, 1, 0, 3.5))}");
        Select(wall);
        Handle[] points = OnRhino.Get(() => Handles.Shown(Doc).Where(h => h.Kind == HandleKind.SolidPoint).ToArray());
        Assert.That(points, Has.Length.EqualTo(1));
        Assert.That(points[0].Place.DistanceTo(new Point3d(1.5, 0, 1.75)), Is.LessThan(1e-6));
        OneAction(() => Type("_MoveObjectPoint _Solid1 4,0,1.75"));
        AssertBox(wall, new Point3d(0, -1, 0), new Point3d(4.5, 1, 3.5), 1e-4);
        Assert.That(Volume(wall), Is.EqualTo(FourMetreWall + (1 * 2 * 3.5) - (0.5 * 0.3 * 2.7)).Within(1e-4));
        Handle[] after = OnRhino.Get(() => Handles.Shown(Doc).Where(h => h.Kind == HandleKind.SolidPoint).ToArray());
        Assert.That(after[0].Place.X, Is.EqualTo(4).Within(1e-6));
    }

    [Test]
    public void AMirroredWallHasItsSolidsMirroredToo()
    {
        Guid wall = Wall(0, 0, 4, 0);
        // Only north of the wall, so that a solid that is only turned shows.
        Type($"_-AddSolids {Run(wall)} {Run(Box(1, 2, 0, 1, 0, 3.5))}");
        Select(wall);
        OneAction(() => Type("_-Mirror _Copy=Yes 10,-5 10,5"));
        Guid[] walls = Ids(ObjectKind.Wall);
        Assert.That(walls, Has.Length.EqualTo(2));
        Guid mirror = walls.Single(w => w != wall);
        AssertBox(mirror, new Point3d(16, -0.15, 0), new Point3d(20, 1, 3.5), 1e-4);
        AssertBox(wall, new Point3d(0, -0.15, 0), new Point3d(4, 1, 3.5), 1e-4);
        Assert.That(Volume(mirror), Is.EqualTo(Volume(wall)).Within(1e-5));
    }

    [Test]
    public void ARotatedAndACopiedWallKeepTheirSolids()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(Box(1, 2, 0, 1, 0, 3.5))}");
        double volume = Volume(wall);
        Select(wall);
        OneAction(() => Type("_-Rotate 0,0 90"));
        AssertBox(wall, new Point3d(-1, 0, 0), new Point3d(0.15, 4, 3.5), 1e-4);
        Assert.That(Volume(wall), Is.EqualTo(volume).Within(1e-5));
        Select(wall);
        OneAction(() => Type("_-Copy 0,0 10,0 _Enter"));
        Guid copy = Ids(ObjectKind.Wall).Single(w => w != wall);
        AssertBox(copy, new Point3d(9, 0, 0), new Point3d(10.15, 4, 3.5), 1e-4);
        Assert.That(Volume(copy), Is.EqualTo(volume).Within(1e-5));
        Select(copy);
        Type("_-ExtractSolids");
        AssertBox(copy, new Point3d(9.85, 0, 0), new Point3d(10.15, 4, 2.7), 1e-4);
        AssertBox(wall, new Point3d(-1, 0, 0), new Point3d(0.15, 4, 3.5), 1e-4);
    }

    [Test]
    public void ASolidIsChosenOnTheDrawingByClickingNearIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-AddSolids {Run(wall)} {Run(Box(0.5, 1, -1, 1, 0, 3.5))}");
        Type($"_-AddSolids {Run(wall)} {Run(Box(3, 3.5, -1, 1, 0, 3.5))}");
        Show("Top", new BoundingBox(-1, -2, 0, 5, 2, 4));
        Point3d near = new(3.25, 0.8, 3.5);
        // The click is the point; it takes the solid that it is on, in the view that is active.
        OneAction(() => Type($"_-ExtractSolids {Run(wall)} {near.X},{near.Y},{near.Z}"));
        Assert.That(Volume(wall), Is.EqualTo(FourMetreWall + (0.5 * 2 * 3.5) - (0.5 * 0.3 * 2.7)).Within(1e-4));
        Guid[] left = OnRhino.Get(() => Doc.Objects.Where(o => o.Geometry is Brep).Select(o => o.Id).ToArray());
        Assert.That(left, Has.Length.EqualTo(1));
        AssertBox(left[0], new Point3d(3, -1, 0), new Point3d(3.5, 1, 3.5), 1e-4);
    }
}
