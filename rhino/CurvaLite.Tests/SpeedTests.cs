using System.Diagnostics;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>
/// Changing one wall in a model with 100 walls and 50 doors, with everything that Rhino does: solids,
/// blocks and undo. The views of a minimised Rhino may not draw, so one case also draws a shaded picture.
/// </summary>
public sealed class SpeedTests : RhinoTest
{
    private const double Limit = 50;
    private const int Times = 21;

    private Guid middle;

    /// <summary>Ten by ten rooms' worth of walls, joined, with a door in every second one.</summary>
    private void MakeModel(string style = "Generic 300 mm")
    {
        OnRhino.Do(() =>
        {
            List<System.Text.Json.Nodes.JsonObject> edits = [];
            var wall = UI.SettingField.Starting(ObjectKind.Wall);
            wall["style"] = style;
            var door = UI.SettingField.Starting(ObjectKind.Door);
            for (int row = 0; row < 10; row++)
            {
                for (int column = 0; column < 5; column++)
                {
                    (double x, double y) = (column * 4, row * 3);
                    Guid along = Guid.NewGuid();
                    middle = row == 5 && column == 2 ? along : middle;
                    edits.Add(Core.Edits.AddWall(along, [x, y], [x + 4, y], wall));
                    edits.Add(Core.Edits.AddWall(Guid.NewGuid(), [x, y], [x, y + 3], wall));
                    edits.Add(Core.Edits.AddDoor(ObjectKind.Door, Guid.NewGuid(), [x + 2, y, 0], null, null, door));
                }
            }
            Models.For(Doc).EditAsAction("Plan", [.. edits]);
            Doc.Views.ActiveView.ActiveViewport.ZoomExtents();
        });
        AssertRight();
        Assert.That((Ids(ObjectKind.Wall).Length, Ids(ObjectKind.Door).Length), Is.EqualTo((100, 50)));
    }

    private static double Measure(string what, Func<int, double> once)
    {
        double[] times = [.. Enumerable.Range(0, Times).Select(once).Order()];
        TestContext.Out.WriteLine(
            $"{what}: median {times[Times / 2]:0.0} ms, fastest {times[0]:0.0} ms, slowest {times[^1]:0.0} ms, {Times} times");
        return times[Times / 2];
    }

    private static double Time(Action action)
    {
        Stopwatch watch = Stopwatch.StartNew();
        action();
        return watch.Elapsed.TotalMilliseconds;
    }

    [TestCase("Generic 300 mm")]
    [TestCase("Outside wall 350 mm")]
    public void ChangingOneWallTakesLessThan50Milliseconds(string style)
    {
        MakeModel(style);
        // Every time another height or place, so that no shape is used again.
        double height = Measure("Height in the Properties panel, undo record included", i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("Height", Core.Edits.Change(ObjectKind.Wall, [middle], "height", 2.5 + (i * 0.013)));
        })));
        AssertRight();
        double end = Measure("Dragging an end point, undo record included", i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("End", Core.Edits.MoveWallEnd(middle, "end", [12, 15 + (i * 0.011)]));
        })));
        AssertRight();
        Select(middle);
        double move = Measure("Rhino's Move command, undo record included", i => OnRhino.Get(() => Time(() =>
            Rhino.RhinoApp.RunScript(Doc.RuntimeSerialNumber, $"_Move 0,0 0,{(i % 2 == 0 ? "0.0" : "-0.0")}{i + 1}", false))));
        AssertRight();
        double undo = Measure("Undo", _ => OnRhino.Get(() => Time(() =>
            Rhino.RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_Undo", false))));
        AssertRight();
        // Taking a picture is slow by itself, so only what the change adds to it counts.
        double still = Measure("A shaded 1600 x 900 picture, nothing changed", _ => OnRhino.Get(() => Time(TakePicture)));
        double changed = Measure("The same picture after dragging an end point", i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("End", Core.Edits.MoveWallEnd(middle, "end", [12, 15.5 + (i * 0.011)]));
            TakePicture();
        })));
        double drawn = changed - still;
        TestContext.Out.WriteLine($"The change and drawing it: {drawn:0.0} ms");
        AssertRight();
        Assert.That(new[] { height, end, move, undo, drawn }, Is.All.LessThan(Limit));
    }

    [Test]
    public void PlacingAndMovingAnOpeningTakesLessThan50Milliseconds()
    {
        MakeModel();
        Guid id = Guid.NewGuid();
        var settings = UI.SettingField.Starting(ObjectKind.Opening);
        // The first opening of a file also writes the records of every wall and door.
        double first = OnRhino.Get(() => Time(() => Models.Find(Doc)!.EditAsAction(
            "Opening", Core.Edits.AddDoor(ObjectKind.Opening, id, [9, 15, 0], null, null, settings))));
        TestContext.Out.WriteLine($"The first opening of a file: {first:0.0} ms");
        AssertRight();
        double move = Measure("Moving an opening, undo record included", i => OnRhino.Get(() => Time(() =>
            Models.Find(Doc)!.EditAsAction("Move", Core.Edits.MoveDoor(id, [8.6 + (i * 0.011), 15, 0])))));
        AssertRight();
        Assert.That(new[] { first, move }, Is.All.LessThan(Limit));
    }

    [Test]
    public void GivingOneWallAStyleTakesLessThan50Milliseconds()
    {
        MakeModel();
        string[] styles = ["Outside wall 350 mm", "Partition 100 mm"];
        double Give(string style) => OnRhino.Get(() => Time(() => Models.Find(Doc)!.EditAsAction(
            "Style", Core.Edits.Change(ObjectKind.Wall, [middle], "style", style))));
        // The first other style of a file also writes the records of every wall and door.
        double first = Give(styles[0]);
        TestContext.Out.WriteLine($"The first other style of a file: {first:0.0} ms");
        double next = Measure("Another style for one wall, undo record included", i => Give(styles[(i + 1) % 2]));
        AssertRight();
        Assert.That(new[] { first, next }, Is.All.LessThan(Limit));
    }

    /// <summary>All walls and doors go along, so every block is moved. The walls are as high as their level.</summary>
    [Test]
    public void ALevelThatMovesABuildingIsMeasured()
    {
        MakeModel();
        Core.Building building = OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0]);
        Guid above = Guid.NewGuid();
        void Edit(System.Text.Json.Nodes.JsonObject edit) => LevelStore.Edit(Doc, edit);
        OnRhino.Do(() => Edit(Core.LevelEdits.AddLevel(above, building.Id)));
        OnRhino.Do(() => Edit(Core.LevelEdits.ChangeLevel(building.Levels[0].Id, "height", 2.7)));
        Measure("The elevation of a building with 100 walls and 50 doors", i => OnRhino.Get(() => Time(() =>
            Edit(Core.LevelEdits.ChangeBuilding(building.Id, "elevation", 0.1 + (i * 0.013))))));
        AssertRight();
        Measure("The height of a level with 100 walls as high as it and 50 doors", i => OnRhino.Get(() => Time(() =>
            Edit(Core.LevelEdits.ChangeLevel(building.Levels[0].Id, "height", 2.8 + (i * 0.013))))));
        AssertRight();
        Assert.That(Ids(ObjectKind.Wall).Select(w => Setting(w, "height")!.GetValue<double>()), Is.All.EqualTo(3.06).Within(1e-9));
    }

    /// <summary>A live section through ten walls, along the whole model. A change must not make the next picture much slower.</summary>
    [TestCase("Generic 300 mm")]
    [TestCase("Outside wall 350 mm")]
    public void ALiveSectionKeepsUpWithTheModel(string style)
    {
        MakeModel(style);
        Guid line = Guid.NewGuid();
        var settings = UI.SettingField.Starting(ObjectKind.Section);
        OnRhino.Do(() => Models.Find(Doc)!.EditAsAction("Section", Core.Edits.AddSection(line, [-1, 13.5], [21, 13.5], [0, 20], settings)));
        double Picture(string what) => Measure(what, _ => OnRhino.Get(() => Time(TakePicture)));
        double whole = Picture("A shaded 1600 x 900 picture of the whole model");
        double first = OnRhino.Get(() =>
        {
            SectionViews.Set(Doc, Doc.Views.ActiveView.ActiveViewport, Models.Find(Doc)!.Get(line)!);
            return Time(TakePicture);
        });
        TestContext.Out.WriteLine($"The first picture of the live section: {first:0.0} ms");
        double live = Picture("The same picture of the live section");
        double Change(string what, Func<int, System.Text.Json.Nodes.JsonObject> edit) => Measure(what, i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("Change", edit(i));
            TakePicture();
        }))) - live;
        double wall = Change("It and changing one wall", i => Core.Edits.MoveWallEnd(middle, "end", [12, 15.5 + (i * 0.011)]));
        double moved = Change("It and another depth of the line", i => Core.Edits.MoveSectionDepth(line, [0, 19 + (i * 0.011)]));
        double cut = Change("It and another place of the line", i => Core.Edits.MoveSectionEnd(line, "end", [21, 13.4 + (i * 0.011)]));
        TestContext.Out.WriteLine($"What they add: {wall:0.0} ms, {moved:0.0} ms and {cut:0.0} ms; the live section itself {live - whole:0.0} ms");
        AssertRight();
        Assert.That(new[] { live - whole, wall }, Is.All.LessThan(Limit));
    }

    /// <summary>A floor plan cuts every wall and door, so all of them have a filled face.</summary>
    [TestCase("Generic 300 mm")]
    [TestCase("Outside wall 350 mm")]
    public void AFloorPlanKeepsUpWithTheModel(string style)
    {
        MakeModel(style);
        double Picture(string what) => Measure(what, _ => OnRhino.Get(() => Time(TakePicture)));
        Guid level = OnRhino.Get(() =>
        {
            Core.LevelPlace first = LevelStore.Of(Doc).Places[0];
            LevelViews.MakePlan(Doc, Doc.Views.ActiveView.ActiveViewport, first);
            LevelViews.SetCut(Doc.Views.ActiveView.ActiveViewport, null);
            return first.Id;
        });
        double whole = Picture("A shaded 1600 x 900 picture from above, without a cut");
        double first = OnRhino.Get(() =>
        {
            LevelViews.SetCut(Doc.Views.ActiveView.ActiveViewport, level);
            return Time(TakePicture);
        });
        TestContext.Out.WriteLine($"The first picture of the floor plan: {first:0.0} ms");
        double still = Picture("The same picture of the floor plan");
        double changed = Measure("The floor plan and changing one wall", i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("End", Core.Edits.MoveWallEnd(middle, "end", [12, 15.5 + (i * 0.011)]));
            TakePicture();
        })));
        double moved = Measure("The floor plan and another cut height", i => OnRhino.Get(() => Time(() =>
        {
            LevelStore.Edit(Doc, Core.LevelEdits.ChangeLevel(level, "cut_plane_height", 1.41 + (i * 0.011)));
            TakePicture();
        })));
        TestContext.Out.WriteLine($"The cut adds {still - whole:0.0} ms, one wall {changed - still:0.0} ms and another height {moved - still:0.0} ms");
        AssertRight();
        Assert.That(new[] { still - whole, changed - still }, Is.All.LessThan(Limit));
    }

    /// <summary>Changing one of 50 slabs with a hole between 100 walls, also while a live section cuts ten of them.</summary>
    [Test]
    public void ChangingOneSlabTakesLessThan50Milliseconds()
    {
        MakeModel();
        Guid slab = Guid.NewGuid(), line = Guid.NewGuid();
        OnRhino.Do(() =>
        {
            System.Text.Json.Nodes.JsonObject Outline(double x, double y) => Core.Edits.OutlineOf(Core.Edits.Area(
            [
                [[x, y], [x + 4, y], [x + 4, y + 3], [x, y + 3]],
                [[x + 1, y + 1], [x + 2, y + 1], [x + 2, y + 2], [x + 1, y + 2]],
            ]));
            var settings = UI.SettingField.Starting(ObjectKind.Slab);
            Models.Find(Doc)!.EditAsAction("Slabs", [.. Enumerable.Range(0, 50).Select(i =>
                Core.Edits.AddSlab(i == 22 ? slab : Guid.NewGuid(), Outline(i % 5 * 4, i / 5 * 3), settings)),
                Core.Edits.AddSection(line, [-1, 13.5], [21, 13.5], [0, 20], UI.SettingField.Starting(ObjectKind.Section))]);
        });
        AssertRight();
        double corner = Measure("Dragging a corner of a slab, undo record included", i => OnRhino.Get(() => Time(() =>
            Models.Find(Doc)!.EditAsAction("Corner", Core.Edits.MoveSlabCorner(slab, 0, 2, [12, 15 + (i * 0.011)])))));
        AssertRight();
        double style = Measure("Another style for one slab, undo record included", i => OnRhino.Get(() => Time(() =>
            Models.Find(Doc)!.EditAsAction("Style", Core.Edits.Change(
                ObjectKind.Slab, [slab], "style", i % 2 == 0 ? "Concrete 200 mm" : "Floor 290 mm")))));
        AssertRight();
        double preview = Measure("Preview for one cursor place, view.Redraw included", i => OnRhino.Get(() =>
        {
            using Display.PreviewConduit conduit = new(Doc);
            return Time(() =>
            {
                conduit.Show(Core.Edits.MoveSlabCorner(slab, 1, 0, [9 + (i * 0.011), 13]), slab);
                Doc.Views.ActiveView.Redraw();
            });
        }));
        double live = OnRhino.Get(() =>
        {
            SectionViews.Set(Doc, Doc.Views.ActiveView.ActiveViewport, Models.Find(Doc)!.Get(line)!);
            return Time(TakePicture);
        });
        TestContext.Out.WriteLine($"The first picture of a live section through walls and slabs: {live:0.0} ms");
        double still = Measure("The same picture", _ => OnRhino.Get(() => Time(TakePicture)));
        double changed = Measure("It and dragging a corner", i => OnRhino.Get(() => Time(() =>
        {
            Models.Find(Doc)!.EditAsAction("Corner", Core.Edits.MoveSlabCorner(slab, 0, 2, [12, 15.5 + (i * 0.011)]));
            TakePicture();
        })));
        TestContext.Out.WriteLine($"The change and drawing it: {changed - still:0.0} ms");
        AssertRight();
        Assert.That(new[] { corner, style, preview, changed - still }, Is.All.LessThan(Limit));
    }

    /// <summary>A plan and a section of 100 walls with layers and 50 doors. They take seconds, so Esc can stop them.</summary>
    [Test]
    public void DrawingsOfAWholeModelAreMeasured()
    {
        MakeModel("Outside wall 350 mm");
        Guid line = Guid.NewGuid();
        var settings = UI.SettingField.Starting(ObjectKind.Section);
        OnRhino.Do(() => Models.Find(Doc)!.EditAsAction("Section", Core.Edits.AddSection(line, [-1, 13.5], [21, 13.5], [0, 20], settings)));
        Guid level = OnRhino.Get(() => LevelStore.Of(Doc).Places[0].Id);
        void Several(string what, System.Text.Json.Nodes.JsonObject edit)
        {
            double[] times = [.. Enumerable.Range(0, 5).Select(_ => OnRhino.Get(() => Time(() =>
            {
                Drawings.MadeDrawing made = Drawings.DrawingMaker.Make(Doc, null, edit)!;
                Assert.That(made.Parts, Is.Not.Empty);
            }))).Order()];
            TestContext.Out.WriteLine($"{what}: median {times[2]:0} ms, fastest {times[0]:0} ms, slowest {times[4]:0} ms, 5 times");
            Assert.That(times[2], Is.LessThan(15_000));
        }
        Several("Making a plan drawing of 100 walls and 50 doors", Core.DrawingEdits.NewPlan(level, [-2, -2], [23, 33]));
        Several("Making a section drawing through ten of them", Core.DrawingEdits.NewSection(line));
        Type("_-PlanDrawing -2,-2 23,33 40,0");
        AssertRight();
        Drawings.PlacedDrawing plan = OnRhino.Get(() => Drawings.DrawingMaker.All(Doc).Single());
        double note = Measure("Finding out whether that plan is out of date", _ => OnRhino.Get(() => Time(() =>
            Assert.That(Drawings.DrawingMaker.Note(Doc, plan, Drawings.DrawingSources.Of(Doc)), Is.Null))));
        Assert.That(note, Is.LessThan(Limit * 2));
    }

    private static void TakePicture()
    {
        using System.Drawing.Bitmap picture = Doc.Views.ActiveView.CaptureToBitmap(
            new System.Drawing.Size(1600, 900), Rhino.Display.DisplayModeDescription.FindByName("Shaded"));
    }

    [Test]
    public void ThePreviewKeepsUpWithTheCursor()
    {
        MakeModel();
        double preview = Measure("Preview for one cursor place, view.Redraw included", i => OnRhino.Get(() =>
        {
            using Display.PreviewConduit conduit = new(Doc);
            return Time(() =>
            {
                conduit.Show(Core.Edits.MoveWallEnd(middle, "end", [12, 15 + (i * 0.011)]), middle);
                Doc.Views.ActiveView.Redraw();
            });
        }));
        Assert.That(preview, Is.LessThan(Limit));
    }
}