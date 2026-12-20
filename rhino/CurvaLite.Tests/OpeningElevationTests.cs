using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Opening elevations: drawings of doors and windows for a schedule, with their references in plan.</summary>
public sealed class OpeningElevationTests : TablesTest
{
    /// <summary>The height of the letters of a size.</summary>
    private const double SizeText = 0.1;

    /// <summary>The opening elevations, from the left.</summary>
    private static Guid[] Elevations() => OnRhino.Get(() =>
        DrawingMaker.All(Doc).Where(d => d.Record.IsElevation).OrderBy(d => Origin(d.Block.Id).X).Select(d => d.Block.Id).ToArray());

    private static Point3d Origin(Guid id) => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(id)).InstanceXform * Point3d.Origin;

    private static string LayerOf(Guid id) => OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(id).Attributes.LayerIndex].Name);

    private static string Mark(Guid id) => Setting(id, "tag")?.GetValue<string>() ?? "";

    /// <summary>A wall along x with doors at 1 and 3 that are the same, a wider one at 5 and a window at 8.</summary>
    private (Guid Wall, Guid[] Doors, Guid Window) Openings()
    {
        Guid wall = Wall(0, 0, 12, 0);
        Guid[] doors = [Door(1, 0), Door(3, 0), Door(5, 0)];
        PanelTests.Change(ObjectKind.Door, [doors[2]], "width", "0.9");
        Guid window = Make($"_-Window {WindowSize} 8,0 8,1 _Enter", ObjectKind.Window);
        return (wall, doors, window);
    }

    /// <summary>Opening elevations of these objects along a line from 20,0 to 30,0. Answers the new ones from the left.</summary>
    private Guid[] Elevate(params Guid[] ids)
    {
        Select(ids);
        Guid[] before = Elevations();
        Type("_OpeningElevation 20,0,0 30,0,0");
        return [.. Elevations().Except(before)];
    }

    [Test]
    public void DoorsThatAreTheSameShareADrawingAndTheirTagsShowInPlan()
    {
        (Guid wall, Guid[] doors, Guid window) = Openings();
        Mark(doors[2], "A1");
        (Guid[] made, string said) = ([], "");
        OneAction(() =>
        {
            made = Elevate([.. doors, window, wall]);
            said = History;
        });
        Assert.That(made, Has.Length.EqualTo(3), said);
        Assert.That(said, Does.Contain("3 opening elevations."));
        Assert.That(doors.Select(Mark), Is.EqualTo(new[] { "D1", "D1", "A1" }), "a tag that was there stays");
        Assert.That(Mark(window), Is.EqualTo("W1"));
        // Doors first, each kind by reference; each drawing shows the reference under it.
        Assert.That(Says(made[0], PartKind.TagLabel, "A1", 0.15), Is.True);
        Assert.That(Says(made[1], PartKind.TagLabel, "D1", 0.15), Is.True);
        Assert.That(Says(made[2], PartKind.TagLabel, "W1", 0.15), Is.True);
        Assert.That(Parts(made[1], PartKind.TagFrame), Has.Length.EqualTo(1), "framed as a tag of the starting style");
        Assert.That(HasLine(made[0], PartKind.Cut, -0.45, 1), Is.True, "the outside of the wider door");
        Assert.That(HasLine(made[1], PartKind.Cut, -0.35, 1), Is.True);
        Assert.That(HasLine(made[2], PartKind.Cut, -0.6, 0.6), Is.True, "the window of the starting style");
        // Side by side from the start of the line, apart.
        Point3d[] at = OnRhino.Get(() => made.Select(Origin).ToArray());
        Assert.That(at.All(p => Math.Abs(p.Y) < 1e-9), Is.True);
        Assert.That(at[0].X, Is.GreaterThan(20.5));
        Assert.That(Reach(made[0]).Max.X + at[0].X, Is.LessThan(Reach(made[1]).Min.X + at[1].X));
        Assert.That(Reach(made[1]).Max.X + at[1].X, Is.LessThan(Reach(made[2]).Min.X + at[2].X));
        Guid[] tags = Ids(ObjectKind.Tag);
        Assert.That(tags, Has.Length.EqualTo(4), "one for each door and window");
        Assert.That(tags.Concat(made).Select(LayerOf).Distinct(), Is.EqualTo(new[] { "Documentation" }));
        Assert.That(OnRhino.Get(() => Doc.Layers.FindName("Tags")), Is.Null, "no other layer is made");
        Assert.That(tags.SelectMany(Words).Order(), Is.EqualTo(new[] { "A1", "D1", "D1", "W1" }), "the plan shows the references");
    }

    [Test]
    public void ItShowsTheSizesAndHowItOpens()
    {
        (_, Guid[] doors, Guid window) = Openings();
        Guid[] made = Elevate(doors[0], window);
        Assert.That(Says(made[0], PartKind.DimensionText, "0.7", SizeText, new BoundingBox(-1, 2, -1, 1, 3, 1)), Is.True, "the width above");
        Assert.That(Says(made[0], PartKind.DimensionText, "2", SizeText, new BoundingBox(-2, 0.5, -1, -0.4, 1.5, 1)), Is.True, "the height left");
        Assert.That(Says(made[1], PartKind.DimensionText, "1.2", SizeText, new BoundingBox(-1, 1.3, -1, 1, 3, 1)), Is.True);
        Assert.That(Parts(made[0], PartKind.Dimension), Has.Length.EqualTo(10));
        // The door opens away from the wall's start, seen from where it opens to: its hinges are on the right.
        Curve swing = (Curve)Parts(made[0], PartKind.Symbol).Single();
        Assert.That(swing.PointAt(swing.Domain.Mid).X, Is.GreaterThan(0.25));
        Assert.That(Parts(made[1], PartKind.Symbol), Has.Length.EqualTo(1), "one leaf");
        // Its lines are those of a plan: as heavy, and on paper as heavy too.
        Dictionary<string, double> weights = OnRhino.Get(() => Placed(made[0]).Block.InstanceDefinition.GetObjects()
            .GroupBy(p => p.Attributes.Name).ToDictionary(g => g.Key, g => g.First().Attributes.PlotWeight));
        Assert.That(weights["Cut"], Is.EqualTo(0.5));
        Assert.That(weights["Beyond"], Is.EqualTo(0.13));
        Assert.That(weights["Symbol"], Is.EqualTo(0.18));
        Assert.That(weights["Dimension"], Is.EqualTo(0.13));
    }

    [Test]
    public void AStyleGivesItsLettersAndLines()
    {
        Assert.That(OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.OpeningElevation).Select(s => s.Name).ToArray()), Is.EqualTo(new[] { "Standard", "Large text" }));
        Wall(0, 0, 8, 0);
        Guid door = Door(1, 0);
        Guid drawing = Elevate(door).Single();
        Assert.That(DrawingSetting(drawing, "style")!.GetValue<string>(), Is.EqualTo("Standard"));
        DrawingsTest.Set(drawing, "style", "Large text");
        Select(drawing);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Says(drawing, PartKind.DimensionText, "0.7", 0.15, new BoundingBox(-1, 2, -1, 1, 3, 1)), Is.True);
    }

    [Test]
    public void ADrawingHasItsStyleToo()
    {
        Wall(0, 0, 8, 0);
        Guid drawing = Elevate(Door(1, 0)).Single();
        Select(drawing);
        Type("_-StyleProperties");
        Assert.That(History, Does.Contain("Standard:"));
    }

    [Test]
    public void ItIsUpdatedWithItsDoorAndMovedByItsControlPoint()
    {
        Wall(0, 0, 8, 0);
        Guid door = Door(1, 0);
        Guid drawing = Elevate(door).Single();
        Assert.That(Note(drawing), Is.EqualTo("Up to date."));
        PanelTests.Change(ObjectKind.Door, [door], "width", "0.9");
        Assert.That(Note(drawing), Does.Contain("Out of date"));
        Assert.That(HasLine(drawing, PartKind.Cut, -0.45, 1), Is.False, "it does not follow by itself");
        Select(drawing);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(HasLine(drawing, PartKind.Cut, -0.45, 1), Is.True);
        Assert.That(Note(drawing), Is.EqualTo("Up to date."));
        DrawingsTest.Set(drawing, "title", "Front door");
        Assert.That(DrawingSetting(drawing, "title")!.GetValue<string>(), Is.EqualTo("Front door"));
        Assert.That(Parts(drawing, PartKind.Title), Is.Not.Empty);
        Select(drawing);
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc).Select(h => h.Name).ToArray()), Is.EqualTo(new[] { "DrawingPlace" }));
        Point3d before = OnRhino.Get(() => Origin(drawing));
        OneAction(() => Type($"_MoveObjectPoint _DrawingPlace {Text(before.X + 5)},{Text(before.Y + 2)},0"));
        Assert.That(OnRhino.Get(() => Origin(drawing)).DistanceTo(before + new Vector3d(5, 2, 0)), Is.LessThan(1e-9));
        Select(door);
        Type("_Delete");
        Assert.That(Note(drawing), Does.Contain("not in the model any more"));
    }

    [Test]
    public void ACopyIsADrawingToo()
    {
        Wall(0, 0, 8, 0);
        Guid drawing = Elevate(Door(1, 0)).Single();
        Select(drawing);
        Type("_Copy 0,0,0 0,10,0 _Enter");
        Assert.That(Elevations(), Has.Length.EqualTo(2));
        Assert.That(Note(Elevations().First(d => d != drawing)), Is.EqualTo("Up to date."));
    }

    [Test]
    public void InMillimetresItHasItsTrueSize()
    {
        NewModel(UnitSystem.Millimeters);
        Wall(0, 0, 8000, 0);
        Guid door = Door(1000, 0);
        Select(door);
        Type("_OpeningElevation 20000,0,0 30000,0,0");
        Guid drawing = Elevations().Single();
        Assert.That(HasLine(drawing, PartKind.Cut, -350, 1000), Is.True);
        Assert.That(Says(drawing, PartKind.DimensionText, "700", SizeText * 1000, new BoundingBox(-1000, 2000, -1, 1000, 3000, 1)), Is.True);
    }

    [Test]
    public void OtherObjectsAreLeftOut()
    {
        Guid wall = Wall(0, 0, 8, 0);
        Guid opening = Opening(3, 0);
        Select(wall, opening);
        Type("_OpeningElevation _Enter");
        Assert.That(Elevations(), Is.Empty);
        Assert.That(Ids(ObjectKind.Tag), Is.Empty);
    }

    /// <summary>50 doors and 50 windows of 6 kinds, from typing the command to the last drawing.</summary>
    [Test]
    public void FiftyDoorsAndFiftyWindowsOfSixKinds()
    {
        Guid[] doors = [.. Enumerable.Range(0, 50).Select(_ => Guid.NewGuid())], windows = [.. doors.Select(_ => Guid.NewGuid())];
        string[] styles = ["One leaf", "Two leaves", "Fixed pane"];
        OnRhino.Do(() =>
        {
            JsonObject wall = SettingField.Starting(ObjectKind.Wall);
            JsonObject Door(int i)
            {
                JsonObject settings = SettingField.Starting(ObjectKind.Door);
                settings["width"] = new[] { 0.7, 0.8, 0.9 }[i % 3];
                return settings;
            }
            JsonObject Window(int i)
            {
                JsonObject settings = SettingField.Starting(ObjectKind.Window);
                settings["style"] = styles[i % 3];
                return settings;
            }
            Models.For(Doc).EditAsAction("Make",
            [
                Edits.AddWall(Guid.NewGuid(), [0, 0], [100, 0], wall),
                Edits.AddWall(Guid.NewGuid(), [0, 6], [100, 6], wall),
                .. doors.Select((id, i) => Edits.AddDoor(ObjectKind.Door, id, [1 + (i * 1.9), 0, 0], null, null, Door(i))),
                .. windows.Select((id, i) => Edits.AddDoor(ObjectKind.Window, id, [1.2 + (i * 1.9), 6, 0], null, null, Window(i))),
            ]);
        });
        AssertRight();
        double[] times = [.. Enumerable.Range(0, 5).Select(_ =>
        {
            Select([.. doors, .. windows]);
            Stopwatch watch = Stopwatch.StartNew();
            Type("_OpeningElevation 0,-10,0 100,-10,0");
            OnRhino.WaitUntilIdle();
            double took = watch.Elapsed.TotalMilliseconds;
            Assert.That(Elevations(), Has.Length.EqualTo(6), History);
            Type("_Undo");
            return took;
        })];
        TestContext.Out.WriteLine($"50 doors and 50 windows of 6 kinds: {string.Join(", ", times.Select(t => $"{t:0} ms"))}");
        Array.Sort(times);
        TestContext.Out.WriteLine($"OpeningElevation with tags and 6 drawings: median {times[2]:0} ms");
        Assert.That(times[2], Is.LessThan(5000));
        AssertRight();
        Assert.That(Ids(ObjectKind.Tag), Is.Empty, "undone with its tags");
    }
}
