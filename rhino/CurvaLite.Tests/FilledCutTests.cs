using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>Solids that a floor plan cut or a hidden level cuts open look filled.</summary>
public sealed class FilledCutTests : SectionsTest
{
    private static readonly string[] Modes = ["Wireframe", "Shaded", "Ghosted", "Rendered", "Technical", "Arctic"];

    private static readonly BoundingBox Plan = new(-1, -1, 0, 9, 4, 1);

    private static bool IsDark(System.Drawing.Color c) => c.GetBrightness() < 0.25;

    /// <summary>Whether there is something dark near a point: a line on a fill, which is lighter.</summary>
    private static bool HasLine(string view, Point3d at) => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        Point2d place = seen.ActiveViewport.WorldToClient(at);
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
        IEnumerable<int> near = Enumerable.Range(-2, 5);
        return near.Any(x => near.Any(y => IsDark(picture.GetPixel((int)place.X + x, (int)place.Y + y))));
    });

    /// <summary>In wireframe, only a fill can be in the middle of a face.</summary>
    [TestCase(false, TestName = "AFloorPlanFillsWhatItCuts")]
    [TestCase(true, TestName = "AFloorPlanFillsWhatItCutsWhenItIsSelected")]
    public void Filled(bool isSelected)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid box = AddBox(5, 0, 0, 6, 1, 3), low = AddBox(7, 0, 0, 8, 1, 1);
        OnRhino.Do(() =>
        {
            Doc.Objects.AddMesh(Mesh.CreateFromBox(new BoundingBox(5, 2, 0, 6, 3, 3), 1, 1, 1));
            // Open, so there is nothing to fill.
            Doc.Objects.AddSurface(Surface.CreateExtrusion(new LineCurve(new Point3d(7, 2, 0), new Point3d(8, 3, 0)), new Vector3d(0, 0, 3)));
        });
        Show("Top", Plan);
        Point3d[] cut = [new(1.3, 0.04, 1.4), new(5.3, 0.4, 1.4), new(5.3, 2.4, 1.4)], not = [new(7.3, 0.4, 1), new(7.3, 2.6, 1.4)];
        Assert.That(cut.Select(p => IsSeen("Top", p, "Wireframe")), Is.All.False, "without a cut");
        string before = State();
        On("Floor 1", (p, _) => p.ToggleCut());
        Select(isSelected ? [wall, box, low] : []);
        Assert.That(cut.Select(p => IsSeen("Top", p, "Wireframe")), Is.All.True);
        Assert.That(not.Select(p => IsSeen("Top", p, "Wireframe")), Is.All.False);
        Assert.That((State(), OnRhino.Get(() => Doc.Objects.Any(o => o is ClippingPlaneObject))), Is.EqualTo((before, false)));
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(cut.Select(p => IsSeen("Top", p, "Wireframe")), Is.All.False, "the cut is off again");
    }

    /// <summary>Rhino draws some modes in several passes, and curves and hatches in the last one.</summary>
    [TestCaseSource(nameof(Modes))]
    public void AFloorPlanShowsColumnsCurvesAndHatchesInEveryMode(string mode)
    {
        Wall(0, 0, 8, 0);
        Make("_-Column 2,2 _Enter _Enter", ObjectKind.Column);
        OnRhino.Do(() =>
        {
            ArcCurve ring = new(new Circle(new Point3d(4, 2, 0.5), 0.4));
            Doc.Objects.AddHatch(Hatch.Create(ring, 0, 0, 1, 0.001)[0]);
            Doc.Objects.AddLine(new Point3d(6, 1, 0.5), new Point3d(6, 3, 0.5));
        });
        Show("Top", Plan);
        On("Floor 1", (p, _) => p.ToggleCut());
        (double Column, double Hatch, double Line, double Beside) seen = OnRhino.Get(() =>
        {
            RhinoView top = View("Top");
            top.ActiveViewport.ConstructionGridVisible = top.ActiveViewport.ConstructionAxesVisible = false;
            using System.Drawing.Bitmap picture = top.CaptureToBitmap(top.ActiveViewport.Size, DisplayModeDescription.FindByName(mode));
            double Darkest(double x, double y)
            {
                Point2d at = top.ActiveViewport.WorldToClient(new Point3d(x, y, 0.5));
                return Enumerable.Range(-2, 5).Min(d => picture.GetPixel((int)at.X + d, (int)at.Y).GetBrightness());
            }
            return (Darkest(2.05, 2.05), Darkest(4, 2), Darkest(6, 2), Darkest(7, 2));
        });
        Assert.That(seen.Hatch, Is.LessThan(0.25), "the hatch");
        Assert.That(seen.Line, Is.LessThan(0.6 * seen.Beside), "the line");
        Assert.That(Math.Abs(seen.Column - seen.Beside), Is.GreaterThan(0.05), "the column");
    }

    [TestCase("Shaded")]
    [TestCase("Rendered")]
    public void WhereWallsJoinTheirFillGoesOn(string mode)
    {
        Wall(0, 0, 8, 0);
        Wall(4, 0, 4, 3);
        Show("Top", Plan);
        On("Floor 1", (p, _) => p.ToggleCut());
        double beside = Colour("Top", new(3.5, 0.05, 1.4), mode).GetBrightness();
        double[] across = [.. Enumerable.Range(-4, 9).Select(i => (double)Colour("Top", new(4.04, 0.15 + (i * 0.01), 1.4), mode).GetBrightness())];
        Assert.That(across, Is.All.EqualTo(beside).Within(0.04));
    }

    /// <summary>The cut is at 1.4 m: at the top of one opening and at the bottom of another. What is below the cut counts.</summary>
    [Test]
    public void ACutAtTheEdgeOfAnOpeningFillsTheRestOfTheWall()
    {
        Wall(0, 0, 8, 0);
        Make("_-Opening _Elevation 0.8 _Height 0.6 _Width 1 2,0 _Enter", ObjectKind.Opening);
        Make("_-Opening _Elevation 1.4 _Height 0.6 _Width 1 5,0 _Enter", ObjectKind.Opening);
        Show("Top", Plan);
        On("Floor 1", (p, _) => p.ToggleCut());
        bool[] filled = [.. new[] { 0.7, 2.3, 3.7, 5.3, 7.3 }.Select(x => IsSeen("Top", new Point3d(x, 0.04, 1.4), "Wireframe"))];
        Assert.That(filled, Is.EqualTo(new[] { true, false, true, true, true }));
    }

    /// <summary>A filled face has the same colour as in a live section.</summary>
    [Test]
    public void AFloorPlanIsFilledAsALiveSection()
    {
        AddBox(1, -1, 0, 2, 1, 3);
        Guid line = Line(0, 0, 4, 0, 2, 3);
        foreach (string mode in Modes)
        {
            Show("Front", new BoundingBox(0, -1, 0, 4, 1, 3));
            Section(line, p => p.ToggleLive());
            System.Drawing.Color section = Colour("Front", new Point3d(1.4, 0, 1.17), mode);
            Section(line, p => p.ToggleLive());
            Show("Top", Plan);
            On("Floor 1", (p, _) => p.ToggleCut());
            System.Drawing.Color plan = Colour("Top", new Point3d(1.4, 0.4, 1.4), mode);
            On("Floor 1", (p, _) => p.ToggleCut());
            Assert.That(plan, Is.EqualTo(section), mode);
        }
    }

    [TestCase(false, TestName = "LayersAndSwingsAreOnTopOfTheFill")]
    [TestCase(true, TestName = "LayersAndSwingsAreOnTopOfTheFillWhenSelected")]
    public void OnTop(bool isSelected)
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Guid door = Door(2, 0);
        Core.CutLines[] lines = OnRhino.Get(() => Models.For(Doc).Core.CutLines(1.4));
        double[][] arc = lines.Single(l => l.Id == door).Lines.First(l => l.Length > 4);
        Point3d swing = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(door)).InstanceXform
            * new Point3d(arc[arc.Length / 2][0], arc[arc.Length / 2][1], 0));
        OnRhino.Do(() =>
        {
            foreach (RhinoObject item in new[] { wall, door }.Select(Doc.Objects.FindId))
            {
                item.Attributes.ObjectColor = System.Drawing.Color.Black;
                item.Attributes.ColorSource = ObjectColorSource.ColorFromObject;
                item.CommitChanges();
            }
        });
        Show("Top", new BoundingBox(0, -0.6, 0, 4, 1, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Point3d layer = new(0.8, 0.035, 1.4), core = new(0.8, -0.08, 1.4);
        if (isSelected)
        {
            System.Drawing.Color[] Colours() => [Colour("Top", core), Colour("Top", layer), Colour("Top", swing)];
            System.Drawing.Color[] black = Colours();
            Select(wall, door);
            Assert.That(Colours().Zip(black).Select(c => c.First != c.Second), Is.All.True, "everything is in the colour of the selection");
            Assert.That(Colour("Top", layer), Is.Not.EqualTo(Colour("Top", core)));
            return;
        }
        Assert.That((IsSeen("Top", core, "Wireframe"), HasLine("Top", core)), Is.EqualTo((true, false)), "the fill");
        Assert.That((HasLine("Top", layer), HasLine("Top", swing)), Is.EqualTo((true, true)), "the lines");
    }

    /// <summary>Three floors, with an object through all of them and the one in the middle hidden.</summary>
    [TestCase(false, TestName = "AHiddenLevelLeavesFilledSolids")]
    [TestCase(true, TestName = "AHiddenLevelLeavesFilledSolidsWhenSelected")]
    public void Opened(bool isSelected)
    {
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 2", (p, _) => p.AddLevel());
        Guid box = AddBox(0, 0, 0, 2, 2, 9);
        Guid wall = Make("_-Wall _Elevation 0 _Height 9 5,-1 5,3 _Enter _Enter", ObjectKind.Wall);
        OnRhino.Do(() =>
        {
            View("Top").ActiveViewport.SetProjection(DefinedViewportProjection.Top, "Top", true);
            View("Front").ActiveViewport.SetCameraLocations(new Point3d(2, 1, 4.5), new Point3d(2, -25, -8));
        });
        // From above only the highest floor hides the rest, so that one is hidden too.
        Show("Top", new BoundingBox(-1, -2, 0, 7, 4, 9));
        Type("Floor 2", r => r.Visible = false);
        Type("Floor 3", r => r.Visible = false);
        Select(isSelected ? [box, wall] : []);
        Point3d[] at = [new(0.7, 0.7, 3), new(5.04, 0.7, 3)];
        foreach (string mode in Modes)
        {
            Assert.That(at.Select(p => IsSeen("Top", p, mode)), Is.All.True, mode);
        }
        Type("Floor 3", r => r.Visible = true);
        // From below, through the gap at the second floor, to the underside of the third.
        OnRhino.Do(() =>
        {
            RhinoViewport view = View("Perspective").ActiveViewport;
            view.SetCameraLocations(new Point3d(1, 1, 6), new Point3d(1, -9, -4));
            view.SetClippingPlanes(new BoundingBox(-1, -2, 0, 7, 4, 9));
            Doc.Views.ActiveView = View("Perspective");
        });
        Type("Floor 2", r => r.Visible = false);
        Assert.That(IsSeen("Perspective", new Point3d(0.9, 0.6, 6), "Wireframe"), Is.True, "the underside of what is above");
        Type("Floor 2", r => r.Visible = true);
        Assert.That(IsSeen("Perspective", new Point3d(0.9, 0.6, 6), "Wireframe"), Is.False);
    }

    /// <summary>The same plan as in the pictures of the levels, with a door and a layered wall, and hidden levels.</summary>
    [Test]
    public void FilledPlansLookRight()
    {
        string? folder = Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 6,4 0,4 0,0 _Enter _Enter");
        Type("_-Wall _Style Partition_100_mm 3.5,0 3.5,4 _Enter _Enter");
        Type($"_-Door {DoorSize} 1.5,0 1.5,1 _Enter");
        Type($"_-Door {DoorSize} 3.5,2 4.5,2 _Enter");
        Type("_-Opening _Elevation 0.8 _Height 1.2 _Width 1.5 4.8,0 _Enter");
        void Save(string name, string view, string mode) => OnRhino.Do(() =>
        {
            using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(
                new System.Drawing.Size(1200, 800), DisplayModeDescription.FindByName(mode));
            picture.Save(Path.Combine(folder!, name + ".png"));
        });
        Activate("Top");
        On("Floor 1", (p, _) => p.ShowPlan());
        foreach (string mode in Modes)
        {
            Save($"plan-{mode.ToLowerInvariant()}", "Top", mode);
        }
        Select(Ids(ObjectKind.Wall)[0], Ids(ObjectKind.Door)[0]);
        Save("plan-selected", "Top", "Wireframe");
        Select();
        OnRhino.Do(() => View("Top").ActiveViewport.ZoomBoundingBox(new BoundingBox(0.6, -0.5, 0, 2.4, 0.9, 1)));
        Save("plan-door", "Top", "Wireframe");
        Activate("Perspective");
        On("Floor 1", (p, _) => p.ToggleCut());
        OnRhino.Do(() => View("Perspective").ActiveViewport.ZoomExtents());
        Save("perspective-cut", "Perspective", "Shaded");
        On("Floor 1", (p, _) => p.ToggleCut());
        On("Floor 1", (p, _) => p.AddLevel());
        On("Floor 2", (p, _) => p.AddLevel());
        Type("_-Wall _Elevation 0 _Height 9 10,0 10,4 _Enter _Enter");
        OnRhino.Do(() =>
        {
            Doc.Objects.AddBrep(new Cylinder(new Circle(new Plane(new Point3d(8, 2, 0), Vector3d.ZAxis), 0.5), 9).ToBrep(true, true));
            View("Perspective").ActiveViewport.ZoomExtents();
        });
        Type("Floor 2", r => r.Visible = false);
        Save("hidden-2", "Perspective", "Shaded");
        Select(Ids(ObjectKind.Wall)[^1]);
        Save("hidden-2-selected", "Perspective", "Shaded");
    }
}
