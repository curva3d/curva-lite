using System.Runtime.InteropServices;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Drawings after they were made: out of date, updated, copied, dragged, saved, printed, and stopped with Esc.</summary>
public sealed class DrawingChangeTests : DrawingsTest
{
    private const string Current = "Up to date.";

    private static void Move(Guid id, double x, double y) => OnRhino.Do(() => Doc.Objects.Transform(id, Transform.Translation(x, y, 0), true));

    private static void SelectNothing() => OnRhino.Do(() => Doc.Objects.UnselectAll());

    [Test]
    public void ADrawingIsOnlyUpdatedWhenAsked()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = AddBox(1, 2, 0, 2, 3, 3);
        Guid far = AddBox(30, 2, 0, 31, 3, 3);
        Guid first = Plan(-1, -1, 5, 5, 10, 0);
        Guid second = Plan(-1, -1, 5, 5, 20, 0);
        Move(far, 1, 0);
        Assert.That(Note(first), Is.EqualTo(Current), "that is not in the drawing");
        string before = State();
        Move(box, 0, 1);
        Assert.That(Note(first), Does.Contain("Out of date"));
        Assert.That(IsFilled(first, 2.5, 3.2), "it is not changed by itself");
        Assert.That(State(), Is.EqualTo(before));
        Select(first);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Note(first), Is.EqualTo(Current));
        Assert.That(Note(second), Does.Contain("Out of date"), "only the selected one");
        Assert.That(IsFilled(first, 2.5, 3.2), Is.False);
        Assert.That(IsFilled(first, 2.5, 4.5));
        // All of them, after a change to a wall.
        Select(wall);
        Type("_Move 0,0 0,0.5");
        SelectNothing();
        Assert.That(Note(first), Does.Contain("Out of date"));
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That((Note(first), Note(second)), Is.EqualTo((Current, Current)));
        Assert.That(IsFilled(second, 2, 1.5));
    }

    [Test]
    public void SettingAViewOnASectionShowsItWithHiddenLines()
    {
        AddBox(1, 1, 0, 2, 2, 2);
        Guid line = Line(0, 0, 4, 0, 2, 3);
        Section(line, p => p.Set());
        string mode = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.DisplayMode.EnglishName);
        Assert.That(mode, Is.EqualTo("Hidden").Or.EqualTo("Technical"));
    }

    [Test]
    public void UpdateDrawingsWithoutADrawingSaysSo()
    {
        Type("_UpdateDrawings");
        Assert.That(History, Does.Contain("There is no plan or section drawing"));
    }

    [Test]
    public void ADrawingWithoutItsLevelStaysAsItIs()
    {
        Guid upper = AddLevel(3);
        AddBox(1, 1, 3, 2, 2, 6);
        string name = LevelName(upper);
        Guid plan = Plan(0, 0, 5, 5, 10, 0, $"_Level {UI.SettingField.AsOption(name)}");
        Guid other = Plan(0, 0, 5, 5, 20, 0, $"_Level {UI.SettingField.AsOption(LevelName(GroundFloor))}");
        OnRhino.Do(() => LevelStore.Edit(Doc, Core.LevelEdits.DeleteLevel(upper)));
        Assert.That(Note(plan), Does.Contain($"The level of drawing “{name}” is not in the model any more"));
        Select(plan);
        string before = State();
        Type("_UpdateDrawings");
        Assert.That(History, Does.Contain("cannot be updated"));
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(IsFilled(plan, 1.5, 1.5));
        // It does not keep another one from being updated, and its texts can still change.
        SelectNothing();
        AddBox(3, 3, 0, 4, 4, 3);
        Type("_UpdateDrawings");
        Assert.That(History, Does.Contain("1 drawing updated"));
        Assert.That(IsFilled(other, 3.5, 3.5));
        OneAction(() => Set(plan, "title", "Old"));
        OneAction(() => Set(plan, "level", LevelName(GroundFloor)));
        Assert.That(Note(plan), Is.EqualTo(Current));
        Assert.That(IsFilled(plan, 3.5, 3.5));
    }

    [Test]
    public void MovingRotatingAndCopyingWorkAsForAnyObject()
    {
        Guid box = AddBox(1, 1, 0, 2, 2, 3);
        Guid plan = Plan(0, 0, 5, 5, 10, 0);
        Select(plan);
        OneAction(() => Type("_Move 0,0 0,-10"));
        Select(plan);
        OneAction(() => Type("_Rotate 10,0 90"));
        Assert.That(Note(plan), Is.EqualTo(Current));
        Guid[] before = Drawings();
        Select(plan);
        OneAction(() => Type("_Copy 0,0 20,0 _Enter"));
        Guid copy = Drawings().Except(before).Single();
        Transform place = OnRhino.Get(() => Placed(copy).Block.InstanceXform);
        Move(box, 2, 0);
        Select(copy);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(IsFilled(copy, 3.5, 1.5));
        Assert.That(IsFilled(plan, 3.5, 1.5), Is.False, "the first one is another drawing");
        Assert.That(OnRhino.Get(() => Placed(copy).Block.InstanceXform), Is.EqualTo(place), "it stays where it was put");
    }

    [TestCase("_AreaCorner3 17,6", 7, 6, 0, 0)]
    [TestCase("_AreaCorner1 9,-1", 6, 6, -1, -1)]
    [TestCase("_AreaCorner2 16,1", 6, 4, 0, 1)]
    [TestCase("_AreaCorner4 8,7", 7, 7, -2, 0)]
    public void ACornerOfTheAreaCanBeDragged(string typed, double width, double height, double left, double bottom)
    {
        AddBox(1, 2, 0, 2, 3, 3);
        Guid plan = Plan(0, 0, 5, 5, 10, 0);
        Point3d Middle() => OnRhino.Get(() => Placed(plan).Block.InstanceXform)
            * Parts(plan, PartKind.Fill).Single().GetBoundingBox(true).Center;
        Point3d middle = Middle();
        Select(plan);
        OneAction(() => Type($"_MoveObjectPoint {typed}"));
        Point3d[] corners = OnRhino.Get(() => Placed(plan).Corners());
        Assert.That(corners[0].DistanceTo(new Point3d(10 + left, bottom, 0)), Is.LessThan(1e-6), corners[0].ToString());
        Assert.That(corners[2].DistanceTo(new Point3d(10 + left + width, bottom + height, 0)), Is.LessThan(1e-6), corners[2].ToString());
        Assert.That(Middle().DistanceTo(middle), Is.LessThan(1e-6), "what is drawn stays in its place");
        Assert.That(Note(plan), Is.EqualTo(Current));
    }

    [Test]
    public void ACornerCanBeDraggedWithTheMouseOnATurnedDrawing()
    {
        AddBox(1, 2, 0, 2, 3, 3);
        Guid plan = Plan(0, 0, 5, 5, 10, 0);
        Select(plan);
        Type("_Rotate 10,0 90");
        Select(plan);
        Show("Top", new BoundingBox(0, -3, 0, 14, 9, 0));
        OnRhino.Do(() => (Rhino.ApplicationSettings.ModelAidSettings.GridSnap, Rhino.ApplicationSettings.ModelAidSettings.Osnap,
            Rhino.ApplicationSettings.ModelAidSettings.Ortho) = (false, false, false));
        Rhino.Display.RhinoView view = OnRhino.Get(() => View("Top"));
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc, view.ActiveViewport)), Has.Length.EqualTo(6));
        // The corner at 5,5 of the drawing is at 5,5 in the model too.
        OneAction(() => MouseMessages.Drag(view, MouseMessages.Pixel(view, new Point3d(5, 5, 0)), MouseMessages.Pixel(view, new Point3d(3, 7, 0))));
        (double width, double height) = OnRhino.Get(() => Placed(plan).Record.Size(1)!.Value);
        Assert.That(width, Is.EqualTo(7).Within(0.1));
        Assert.That(height, Is.EqualTo(7).Within(0.1));
    }

    [Test]
    public void AnAreaWithoutSizeIsRefused()
    {
        AddBox(1, 2, 0, 2, 3, 3);
        Guid plan = Plan(0, 0, 5, 5, 10, 0);
        Select(plan);
        string before = State();
        Type("_MoveObjectPoint _AreaCorner3 10,4");
        Assert.That(History, Does.Contain("too small"));
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void SavedAndOpenedItIsStillUpToDate()
    {
        Type("_-Wall _Style Outside_wall_350_mm 0.123,0 4.4567,1.3 _Enter _Enter");
        OnRhino.Do(() => Doc.Objects.AddSphere(new Sphere(new Point3d(2, 3, 1), 1.2345)));
        Guid plan = Plan(-1, -1, 6, 6, 10, 0);
        Guid section = Line(-1, 3, 6, 3, 0, 6);
        Guid drawn = SectionOf("S1", 10, 10);
        string file = File("drawings.3dm");
        OnRhino.Do(() => Assert.That(Doc.WriteFile(file, new FileWriteOptions()), Is.True));
        string before = State();
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That((Note(plan), Note(drawn)), Is.EqualTo((Current, Current)));
        OnRhino.Do(() => Doc.Objects.Delete(section, true));
        Assert.That(Drawings(), Does.Not.Contain(drawn), "the drawing goes with its section line");
        OneAction(() => Set(plan, "show_boundary", "No"));
    }

    /// <summary>The file is read by itself, as another program would: only ordinary things are in the block.</summary>
    [Test]
    public void WithoutThePlugInItIsAnOrdinaryBlock()
    {
        Wall(0, 0, 4, 0);
        Door(2, 0);
        AddBox(1, 2, 0, 2, 3, 0.5);
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        string file = File("drawing-plain.3dm");
        OnRhino.Do(() => Assert.That(Doc.WriteFile(file, new FileWriteOptions()), Is.True));
        using File3dm read = File3dm.Read(file);
        InstanceReferenceGeometry placed = (InstanceReferenceGeometry)read.Objects.Single(o => o.Id == plan).Geometry;
        InstanceDefinitionGeometry definition = read.AllInstanceDefinitions.Single(d => d.Id == placed.ParentIdefId);
        File3dmObject[] parts = [.. definition.GetObjectIds().Select(id => read.Objects.FindId(id))];
        Assert.That(parts.Select(p => p.Attributes.Name).Distinct(), Is.EquivalentTo(new[] { "Cut", "Fill", "Beyond", "Symbol", "Boundary", "Title" }));
        foreach (File3dmObject part in parts)
        {
            Assert.That(part.Geometry, Is.InstanceOf<Curve>().Or.InstanceOf<Hatch>());
            Assert.That(part.Attributes.PlotWeightSource, Is.EqualTo(ObjectPlotWeightSource.PlotWeightFromObject));
            Assert.That(part.Attributes.PlotWeight, Is.EqualTo(DrawingBlocks.Weight(Enum.Parse<PartKind>(part.Attributes.Name))));
        }
    }

    /// <summary>Measured on paper: 1 m in the model is 100 mm, at 600 dots in an inch.</summary>
    [Test]
    public void LinesPrintWithTheirOwnWeight()
    {
        AddBox(0.5, 0.2, 0, 1, 0.8, 3);
        AddBox(1.5, 0.2, 0, 2, 0.8, 0.5);
        Guid plan = Plan(0, 0, 3, 1, 10, 0);
        Set(plan, "title", "");
        const double Dpi = 600;
        int width = (int)(300 * Dpi / 25.4), height = (int)(100 * Dpi / 25.4);
        using System.Drawing.Bitmap paper = Print(new BoundingBox(10, 0, 0, 13, 1, 0), width, height, Dpi);
        double Thick(double x)
        {
            int middle = (int)(x / 3 * width);
            int dark = Enumerable.Range(middle - 40, 80).Count(i => paper.GetPixel(i, height / 2).GetBrightness() < 0.4);
            return dark * 25.4 / Dpi;
        }
        TestContext.Out.WriteLine($"The lines on paper: cut {Thick(0.5):0.00} mm, beyond {Thick(1.5):0.00} mm");
        Assert.That(Thick(0.5), Is.EqualTo(0.5).Within(0.1), "what is cut");
        Assert.That(Thick(1.5), Is.EqualTo(0.13).Within(0.07), "what is behind it");
        Assert.That(paper.GetPixel((int)(0.75 / 3 * width), height / 2).GetBrightness(), Is.EqualTo(200 / 255d).Within(0.02), "the fill");
    }

    [Test]
    public void AnotherLayerTakesThePartsAlong()
    {
        AddBox(1, 1, 0, 2, 2, 3);
        Guid plan = Plan(0, 0, 5, 5, 10, 0);
        int[] Layers() => OnRhino.Get(() => Placed(plan).Block.InstanceDefinition.GetObjects()
            .Select(p => p.Attributes.LayerIndex).Distinct().ToArray());
        int layer = OnRhino.Get(() => Doc.Layers.Add("Sheets", System.Drawing.Color.Red));
        Select(plan);
        OneAction(() => Type("_-ChangeLayer Sheets"));
        Assert.That(Layers(), Is.EqualTo(new[] { layer }));
        // And without a command, as the properties do it.
        OneAction(() => OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Layer");
            ObjectAttributes attributes = Doc.Objects.FindId(plan).Attributes.Duplicate();
            attributes.LayerIndex = 0;
            Doc.Objects.ModifyAttributes(plan, attributes, true);
            Doc.EndUndoRecord(record);
        }));
        Assert.That(Layers(), Is.EqualTo(new[] { 0 }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnotherUnitKeepsTheDrawingRight(bool scale)
    {
        NewModel(UnitSystem.Millimeters);
        Wall(0, 0, 4000, 0);
        AddBox(1000, 2000, 0, 2000, 3000, 3000);
        Guid plan = Plan(-1000, -1000, 5000, 4000, 10000, 0);
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Meters, scale));
        OnRhino.WaitUntilIdle();
        AssertRight();
        // When the model is not scaled, its numbers stay: 4000 is 4 km then.
        double size = scale ? 1 : 1000;
        Point3d corner = OnRhino.Get(() => Placed(plan).Corners()[2]);
        Assert.That(corner.DistanceTo(new Point3d(16, 5, 0) * size), Is.LessThan(1e-6 * size), corner.ToString());
        Assert.That(Note(plan), scale ? Is.EqualTo(Current) : Does.Contain("Out of date"));
        Select(plan);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Note(plan), Is.EqualTo(Current));
        Assert.That(OnRhino.Get(() => Placed(plan).Corners()[2]).DistanceTo(corner), Is.LessThan(1e-6 * size));
        Assert.That(IsFilled(plan, 2.5 * size, 3.5 * size), "the box, in the new unit");
        Select(plan);
        OneAction(() => Type($"_MoveObjectPoint _AreaCorner3 {Text(17 * size)},{Text(6 * size)}"));
        Assert.That(OnRhino.Get(() => Placed(plan).Corners()[2]).DistanceTo(new Point3d(17, 6, 0) * size), Is.LessThan(1e-6 * size));
    }

    /// <summary>The preview hangs on the cursor until the click that puts the drawing down.</summary>
    [Test]
    public void ADrawingIsPlacedWithTheMouse()
    {
        AddBox(1, 1, 0, 2, 2, 3);
        Show("Top", new BoundingBox(0, -2, 0, 14, 8, 0));
        OnRhino.Do(() => (Rhino.ApplicationSettings.ModelAidSettings.GridSnap, Rhino.ApplicationSettings.ModelAidSettings.Osnap) = (false, false));
        Rhino.Display.RhinoView view = OnRhino.Get(() => View("Top"));
        using ManualResetEventSlim done = new();
        RhinoApp.InvokeOnUiThread(() =>
        {
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_-PlanDrawing 0,0 4,4 _Pause", true);
            done.Set();
        });
        Assert.That(SpinWait.SpinUntil(() => OnRhino.Now(() => RhinoApp.CommandPrompt).StartsWith("Place of", StringComparison.Ordinal),
            TimeSpan.FromSeconds(20)), Is.True, "the command asks for the place");
        System.Drawing.Point place = MouseMessages.Pixel(view, new Point3d(8, 1, 0));
        MouseMessages.Drag(view, place, place);
        Assert.That(done.Wait(TimeSpan.FromSeconds(20)), Is.True);
        OnRhino.WaitUntilIdle();
        AssertRight();
        Point3d at = OnRhino.Get(() => Placed(DrawingMaker.All(Doc).Single().Block.Id).Plane().Origin);
        Assert.That(at.DistanceTo(new Point3d(8, 1, 0)), Is.LessThan(0.1), at.ToString());
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr key, IntPtr place);

    /// <summary>Escape goes only to this Rhino. The real keyboard is not used.</summary>
    private static void PressEscape()
    {
        IntPtr window = OnRhino.Now(RhinoApp.MainWindowHandle);
        PostMessage(window, 0x100, 0x1b, 0x00010001);
        PostMessage(window, 0x101, 0x1b, unchecked((int)0xC0010001));
    }

    [Test]
    public void EscWhileItIsMadeChangesNothing()
    {
        OnRhino.Do(() =>
        {
            // Enough to take some seconds.
            for (int i = 0; i < 400; i++)
            {
                Plane at = new(new Point3d(i % 20 * 3, i / 20 * 3, 0.4), new Vector3d(i, 1, 3));
                Doc.Objects.AddBrep(new Torus(at, 1, 0.3).ToRevSurface().ToBrep());
            }
        });
        string before = State();
        using ManualResetEventSlim done = new();
        RhinoApp.InvokeOnUiThread(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_-PlanDrawing -5,-5 70,70 100,0", true);
            done.Set();
        });
        Thread.Sleep(1500);
        Assert.That(done.IsSet, Is.False, "it was ready before Esc");
        PressEscape();
        Assert.That(done.Wait(TimeSpan.FromSeconds(60)), Is.True);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText), Does.Contain("Stopped. Nothing has changed."));
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(Command.InCommand), Is.False);
    }
}
