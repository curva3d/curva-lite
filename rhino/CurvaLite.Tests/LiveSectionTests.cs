using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>What a view with a live section shows, what can be selected in it, and the Sections panel.</summary>
public sealed class LiveSectionTests : SectionsTest
{
    /// <summary>
    /// Boxes of 1 m around a section line from 0 to 10 along x that sees 4 m: cut, behind it, in front, too far, past its
    /// end, and through its end.
    /// </summary>
    private (Guid Line, Dictionary<string, Guid> Boxes) MakeBoxes()
    {
        Dictionary<string, Guid> boxes = new()
        {
            ["cut"] = AddBox(1, -0.5, 0, 2, 0.5, 2),
            ["behind"] = AddBox(3, 2, 0, 4, 3, 2),
            ["front"] = AddBox(5, -3, 0, 6, -2, 2),
            ["far"] = AddBox(7, 5, 0, 8, 6, 2),
            ["past"] = AddBox(12, 1, 0, 13, 2, 2),
            ["end"] = AddBox(9, 1, 0, 11, 2, 2),
        };
        return (Line(0, 0, 10, 0, 5, 4), boxes);
    }

    private static Point3d Middle(Guid id) => Box(id).Center;

    private static readonly BoundingBox Around = new(-1, -1, -0.5, 14, 2, 4);

    [Test]
    public void ItHidesWhatIsInFrontTooFarAndPastTheEnds()
    {
        (Guid line, Dictionary<string, Guid> boxes) = MakeBoxes();
        Show("Front", Around);
        string before = State();
        Assert.That(boxes.Values.Select(b => IsSeen("Front", Middle(b))), Is.All.True);
        Section(line, p => p.ToggleLive());
        Dictionary<string, bool> seen = boxes.ToDictionary(b => b.Key, b => IsSeen("Front", Middle(b.Value) - new Vector3d(b.Key == "end" ? 0.5 : 0, 0, 0)));
        Assert.That(seen.Where(s => s.Value).Select(s => s.Key), Is.EquivalentTo(new[] { "cut", "behind", "end" }));
        Assert.That(IsSeen("Front", new Point3d(10.5, 1.5, 1)), Is.False, "the other half of what goes through the end");
        // Only in that view, and nothing in the document is different.
        Show("Top", new BoundingBox(-1, -4, 0, 14, 7, 1));
        Assert.That(boxes.Values.Select(b => IsSeen("Top", Middle(b) + new Vector3d(0.1, 0.1, 0))), Is.All.True);
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Objects.Any(o => o is ClippingPlaneObject)), Is.False);
        Activate("Front");
        Section(line, p => p.ToggleLive());
        Assert.That((LiveIn("Front"), IsSeen("Front", Middle(boxes["front"]))), Is.EqualTo(((Guid?)null, true)));
    }

    [Test]
    public void ALineWithJogsCutsEachPieceAlongItself()
    {
        Dictionary<string, Guid> boxes = new()
        {
            ["a"] = AddBox(1, -0.5, 0, 2, 0.5, 2),
            ["b"] = AddBox(5, 1.5, 0, 6, 2.5, 2),
            ["c"] = AddBox(6.5, -0.5, 0, 7.5, 0.5, 2),
            ["d"] = AddBox(2.5, 3, 0, 3.5, 3.5, 2),
        };
        Guid line = Make("_-SectionLine 0,0 4,0 4,2 8,2 _Enter 2,4 _Enter", ObjectKind.Section);
        Show("Front", new BoundingBox(-1, -1, -0.5, 10, 6, 4));
        Section(line, p => p.ToggleLive());
        string pieces = OnRhino.Get(() => $"{SeenSpace.In(Doc, View("Front").ActiveViewport)?.Length} pieces, {Models.Find(Doc)!.Get(line)!.SectionView!.Pieces.Length} in the line");
        Dictionary<string, bool> seen = boxes.ToDictionary(b => b.Key, b => IsSeen("Front", Middle(b.Value)));
        Assert.That(seen.Where(s => s.Value).Select(s => s.Key), Is.EquivalentTo(new[] { "a", "b", "d" }), History + pieces);
    }

    /// <summary>In wireframe only a fill can be in the middle of a face.</summary>
    [Test]
    public void WhatItCutsIsFilled()
    {
        (Guid line, _) = MakeBoxes();
        Guid wall = Wall(3, -1, 3, 1);
        OnRhino.Do(() =>
        {
            Doc.Objects.AddMesh(Mesh.CreateFromBox(new BoundingBox(5, -0.5, 0, 6, 0.5, 2), 1, 1, 1));
            Doc.Objects.AddExtrusion(Extrusion.CreateBoxExtrusion(new Box(new BoundingBox(7, -0.5, 0, 8, 0.5, 2))));
            Doc.Objects.AddBrep(new Cylinder(new Circle(new Plane(new Point3d(8.6, 0, 0), Vector3d.ZAxis), 0.4), 2).ToBrep(true, true));
            // Open, so there is nothing to fill.
            Doc.Objects.AddSurface(new PlaneSurface(new Plane(new Point3d(4, -1, 0.1), Vector3d.XAxis, Vector3d.YAxis), new Interval(0, 0.6), new Interval(0, 2)));
        });
        Section(line, p => p.Set());
        double[] filled = [1.5, 3.0, 5.4, 7.4, 8.5];
        foreach (string mode in new[] { "Wireframe", "Shaded", "Ghosted", "Rendered", "Technical", "Arctic" })
        {
            string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
            Assert.That(filled.Select(x => IsSeen(view, new Point3d(x, 0, 1.17), mode)), Is.All.True, mode);
            Assert.That(IsSeen(view, new Point3d(2.5, 0, 1.17), mode), Is.False, mode);
        }
        Assert.That(Box(wall).IsValid, Is.True);
    }

    [Test]
    public void ItFollowsTheLineAndTheModel()
    {
        Guid line = Line(0, 0, 10, 0, 5, 4);
        Guid box = AddBox(5, -3, 0, 6, -2, 2);
        Section(line, p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        Point3d at = new(5.5, -2.5, 1.17);
        Assert.That(IsSeen(view, at), Is.False);
        Select(line);
        Type("_Move 0,0 0,-2.5");
        Assert.That(IsSeen(view, at, "Wireframe"), Is.True, "cut and filled");
        Type("_Undo");
        Assert.That(IsSeen(view, at), Is.False);
        Select(box);
        Type("_Move 0,0 0,2.5");
        Assert.That(IsSeen(view, at, "Wireframe"), Is.True, "the model came to the line");
        // Deleting the line turns it off, and undo brings it back.
        Section(line, p => p.Delete());
        Assert.That((LiveIn(view), Exists(line)), Is.EqualTo(((Guid?)null, false)));
        Type("_Undo");
        Assert.That(LiveIn(view), Is.EqualTo((Guid?)line));
    }

    /// <summary>A block of the user, with solids inside blocks, that is edited while a view shows it cut.</summary>
    [Test]
    public void ABlockThatIsEditedIsCutAsItIsNow()
    {
        Guid line = Line(0, 0, 10, 0, 5, 4);
        int definition = 0;
        OnRhino.Do(() =>
        {
            static Brep Solid(double size) => new Box(new BoundingBox(0, -0.5, 0, size, 0.5, 2)).ToBrep();
            int inner = Doc.InstanceDefinitions.Add("Inner", "", Point3d.Origin, [Solid(1)]);
            definition = Doc.InstanceDefinitions.Add("Outer", "", Point3d.Origin,
                [new InstanceReferenceGeometry(Doc.InstanceDefinitions[inner].Id, Transform.Translation(2, 0, 0))], [new ObjectAttributes()]);
            Doc.Objects.AddInstanceObject(definition, Transform.Translation(1, 0, 0));
        });
        Section(line, p => p.Set());
        string view = OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);
        bool[] Seen() => [IsSeen(view, new Point3d(3.4, 0, 1.17), "Wireframe"), IsSeen(view, new Point3d(6.4, 0, 1.17), "Wireframe")];
        Assert.That(Seen(), Is.EqualTo(new[] { true, false }));
        OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Edit a block");
            Doc.InstanceDefinitions.ModifyGeometry(definition, [new Box(new BoundingBox(5, -0.5, 0, 6, 0.5, 2)).ToBrep()]);
            Doc.EndUndoRecord(record);
        });
        Assert.That(Seen(), Is.EqualTo(new[] { false, true }));
        Type("_Undo");
        Assert.That(Seen(), Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void ADetailOfALayoutCanShowALiveSection()
    {
        Guid line = Line(0, 0, 4, 0, 2, 3, "S1");
        Rhino.Display.RhinoPageView page = null!;
        Guid detail = Guid.Empty;
        OnRhino.Do(() =>
        {
            page = Doc.Views.AddPageView("Sheet", 297, 210);
            detail = page.AddDetailView("Detail", new Rhino.Geometry.Point2d(10, 10), new Rhino.Geometry.Point2d(287, 200), Rhino.Display.DefinedViewportProjection.Top).Id;
            Doc.Views.ActiveView = page;
            page.SetActiveDetail("Detail", true);
        });
        InSections(p =>
        {
            p.Select(line);
            p.ToggleLive();
            Assert.That(p.Message, Is.Empty, "the panel works in an active detail");
        });
        Assert.That(OnRhino.Get(() => SectionViews.Live(Doc, ((Rhino.DocObjects.DetailViewObject)Doc.Objects.FindId(detail)).Viewport)?.Record.Id), Is.EqualTo(line));
        OnRhino.Do(() => page.Close());
    }

    [Test]
    public void OneViewHasASectionAndAnotherACut()
    {
        Guid line = Line(0, 0, 10, 0, 5, 4);
        Guid low = AddBox(1, 1, 0, 2, 2, 1), high = AddBox(3, 1, 2, 4, 2, 3), front = AddBox(5, -2, 0, 6, -1, 1);
        Show("Top", Around);
        On("Floor 1", (p, _) => p.ToggleCut());
        Show("Front", Around);
        Section(line, p => p.ToggleLive());
        bool[] Seen(string view) => [.. new[] { low, high, front }.Select(b => IsSeen(view, Middle(b)))];
        Assert.That(Seen("Front"), Is.EqualTo(new[] { true, true, false }));
        Show("Top", new BoundingBox(-1, -3, 0, 12, 5, 1));
        Assert.That((Seen("Top"), LiveIn("Top"), CutOf("Front")), Is.EqualTo((new[] { true, false, true }, (Guid?)null, (double?)null)));
        // Both in one view.
        Section(line, p => p.ToggleLive());
        Assert.That(Seen("Top"), Is.EqualTo(new[] { true, false, false }));
        Assert.That(CutOf("Top"), Is.Not.Null);
        // Set turns the cut of the view off.
        Section(line, p => p.Set());
        Assert.That(OnRhino.Get(() => LevelViews.Cut(Doc, Doc.Views.ActiveView.ActiveViewport)), Is.Null);
    }

    [Test]
    public void AlignLooksStraightAtIt()
    {
        Guid line = Line(0, 0, 10, 0, 5, -4);
        AddBox(1, -3, 0, 2, -2, 5);
        Activate("Perspective");
        Section(line, p => p.Align());
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            Assert.That((view.IsParallelProjection, view.CameraDirection.IsParallelTo(-Vector3d.YAxis), view.CameraUp.IsParallelTo(Vector3d.ZAxis)), Is.EqualTo((true, 1, 1)));
        });
        Section(line, p => p.Set());
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            foreach (Point3d corner in new[] { new Point3d(0, 0, 0), new Point3d(10, 0, 5) })
            {
                Point2d at = view.WorldToClient(corner);
                Assert.That(at.X > 0 && at.Y > 0 && at.X < view.Size.Width && at.Y < view.Size.Height, Is.True, $"{corner} at {at}");
            }
            Assert.That(Math.Abs(view.WorldToClient(new Point3d(0, 0, 0)).X - view.WorldToClient(new Point3d(10, 0, 0)).X), Is.GreaterThan(view.Size.Width * 0.4));
        });
    }

    private static Guid[] Selected() => OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray());

    private static Guid[] Click(Point3d at)
    {
        RhinoView view = OnRhino.Get(() => { Doc.Objects.UnselectAll(); return Doc.Views.ActiveView; });
        System.Drawing.Point place = MouseMessages.Pixel(view, at);
        MouseMessages.Drag(view, place, place);
        return Selected();
    }

    private static Guid[] Rectangle(bool crosses, double right = 0)
    {
        RhinoView view = OnRhino.Get(() => { Doc.Objects.UnselectAll(); return Doc.Views.ActiveView; });
        System.Drawing.Size size = OnRhino.Get(() => view.ActiveViewport.Size);
        int end = right == 0 ? size.Width - 4 : MouseMessages.Pixel(view, new Point3d(right, 0, 0)).X;
        System.Drawing.Point a = new(3, 3), b = new(end, size.Height - 4);
        MouseMessages.Drag(view, crosses ? b : a, crosses ? a : b);
        return Selected();
    }

    [TestCase("Front", "Wireframe")]
    [TestCase("Front", "Shaded")]
    [TestCase("Perspective", "Shaded")]
    public void WhatItHidesCannotBeSelected(string name, string mode)
    {
        (Guid line, Dictionary<string, Guid> boxes) = MakeBoxes();
        Show(name, new BoundingBox(-1, -3, -0.5, 14, 6, 4));
        OnRhino.Do(() => Doc.Views.ActiveView.ActiveViewport.DisplayMode = DisplayModeDescription.FindByName(mode));
        Section(line, p => p.ToggleLive());
        // On the middle of an upright edge, which no other box covers.
        Point3d Edge(string box, bool right = false) => new(right ? Box(boxes[box]).Max.X : Box(boxes[box]).Min.X, Box(boxes[box]).Min.Y, 1);
        Assert.That(Click(Edge("behind")), Is.EqualTo(new[] { boxes["behind"] }));
        Assert.That(Click(Edge("end")), Is.EqualTo(new[] { boxes["end"] }));
        Assert.That(Click(Edge("end", true)), Is.Empty);
        foreach (string hidden in new[] { "front", "far", "past" })
        {
            Assert.That(Click(Edge(hidden)), Is.Empty, hidden);
        }
        // The edge of the cut, in the middle of the box.
        Assert.That(Click(new Point3d(1, 0, 1)), Is.EqualTo(new[] { boxes["cut"] }), "the edge of the cut");
        Assert.That(Rectangle(true), Is.EquivalentTo(new[] { "cut", "behind", "end" }.Select(b => boxes[b])));
        Assert.That(Rectangle(false), Is.EquivalentTo(new[] { "cut", "behind", "end" }.Select(b => boxes[b])));
        Assert.That(OnRhino.Get(() => Doc.Objects.All(o => o.IsNormal)), Is.True);
    }

    [Test]
    public void AWallThroughTheWholeSectionIsSelectedAtItsCut()
    {
        Guid line = Line(0, 0, 10, 0, 5, 2);
        Guid wall = Wall(3, -6, 3, 6);
        Section(line, p => p.Set());
        Assert.That(Click(new Point3d(2.85, 0, 1.3)), Is.EqualTo(new[] { wall }));
        Assert.That(Rectangle(true, 4), Is.EqualTo(new[] { wall }));
        Assert.That(Click(new Point3d(6, 0, 1.3)), Is.Empty);
    }

    /// <summary>
    /// A command has a list of its own, so what cannot be taken out of it is said. What is in front and too far stays out.
    /// </summary>
    [Test]
    public void ACommandThatAsksForObjectsGetsOnlyWhatIsPastTheEndsAndTheLineToo()
    {
        (Guid line, Dictionary<string, Guid> boxes) = MakeBoxes();
        Section(line, p => p.Align());
        RhinoView view = OnRhino.Get(() => Doc.Views.ActiveView);
        OnRhino.Do(() =>
        {
            view.Maximized = true;
            view.ActiveViewport.Magnify(0.5, false);
            Doc.Objects.UnselectAll();
        });
        System.Drawing.Size size = OnRhino.Get(() => view.ActiveViewport.Size);
        void Press(string keys)
        {
            OnRhino.Now(() =>
            {
                RhinoApp.SendKeystrokes(keys, true);
                return 0;
            });
            Thread.Sleep(700);
        }
        Press("_Hide");
        Assert.That(OnRhino.Now(() => Rhino.Input.RhinoGet.InGetObject(Doc)), Is.True);
        MouseMessages.Drag(view, new(size.Width - 4, size.Height - 4), new(3, 3));
        Thread.Sleep(500);
        string said = OnRhino.Now(() => RhinoApp.CommandHistoryWindowText);
        Press("");
        OnRhino.WaitUntilIdle();
        string[] hidden = OnRhino.Get(() => boxes.Where(b => Doc.Objects.FindId(b.Value).IsHidden).Select(b => b.Key).ToArray());
        Assert.That(hidden, Is.EquivalentTo(new[] { "cut", "behind", "end", "past" }), said);
        Assert.That(said, Does.Contain("2 objects that this view hides are selected too."), "what is past the end, and the section line");
    }

    [Test]
    public void ItShowsNoSectionLinesAndNoControlPointsOfThem()
    {
        Guid line = Line(0, 0, 4, 0, 2, 3);
        Guid other = Line(1, 1, 3, 1, 2, 2);
        Show("Top", new BoundingBox(-1, -1, 0, 5, 4, 1));
        Assert.That(IsDrawn("Top", new Point3d(2, 1, 0)), Is.True);
        Section(line, p => p.ToggleLive());
        Assert.That(IsDrawn("Top", new Point3d(2, 1, 0)), Is.False);
        Assert.That(Click(new Point3d(2, 1, 0)), Is.Empty);
        Select(other);
        Assert.That(OnRhino.Get(() => Display.Handles.Hit(Doc, View("Top").ActiveViewport, Point(new Point3d(1, 1, 0)))), Is.Null);
        Section(line, p => p.ToggleLive());
        Select(other);
        Assert.That(OnRhino.Get(() => Display.Handles.Hit(Doc, View("Top").ActiveViewport, Point(new Point3d(1, 1, 0)))), Is.Not.Null);
        System.Drawing.Point Point(Point3d at)
        {
            Point2d c = View("Top").ActiveViewport.WorldToClient(at);
            return new((int)c.X, (int)c.Y);
        }
    }

    /// <summary>Two walls in the same line, as a section sees only one of them, and one that goes through it.</summary>
    [Test]
    public void ADoorTakesNoWallThatTheSectionHides()
    {
        Guid line = Line(-1, 0, 11, 0, 5, 4);
        Guid front = Wall(0, -2, 4, -2), behind = Wall(0, 2, 4, 2), across = Wall(8, -3, 8, 3);
        Activate("Top");
        Assert.That(Host(Door(1, -2)), Is.EqualTo(front), "nothing is hidden yet");
        Section(line, p => p.ToggleLive());
        Select();
        Assert.That(Host(Make($"_-Door {DoorSize} 3,-2 3,-1 1,0 _Enter", ObjectKind.Door)), Is.Null, "its wall is hidden");
        Assert.That(Host(Make($"_-Opening {OpeningSize} 2.2,-2 2.2,-1 _Enter", ObjectKind.Opening)), Is.Null, "its wall is hidden");
        Assert.That((Host(Door(1, 2)), Host(Opening(3, 2))), Is.EqualTo(((Guid?)behind, (Guid?)behind)));
        // Also where the part under the cursor is hidden, as with levels: the view shows this wall.
        Assert.That(Host(Door(8, 1)), Is.EqualTo(across));
        // Another view shows everything.
        Activate("Perspective");
        Assert.That(Host(Opening(3.2, -2)), Is.EqualTo(front));
    }

    [Test]
    public void ADoorThatIsDraggedTakesNoWallThatTheSectionHides()
    {
        Guid line = Line(-1, 0, 11, 0, 5, 4);
        Wall(0, -2, 4, -2);
        Guid behind = Wall(0, 2, 4, 2);
        Guid door = Door(2, 2);
        Activate("Top");
        Section(line, p => p.ToggleLive());
        Select(door);
        OneAction(() => Type("_MoveObjectPoint _BaseCentre 2,-2"));
        Assert.That(Host(door), Is.Null, "that wall is hidden");
        Activate("Perspective");
        Select(door);
        Type("_Undo");
        Assert.That(Host(door), Is.EqualTo(behind));
    }

    /// <summary>The places of the control points of the selected object that a view lets the user press.</summary>
    private static int Pressable(string view) => OnRhino.Get(() =>
    {
        RhinoViewport seen = View(view).ActiveViewport;
        return Display.Handles.Shown(Doc).Count(h => h.OnScreen(seen) is { } at
            && Display.Handles.Hit(Doc, seen, new((int)Math.Round(at.To.X), (int)Math.Round(at.To.Y))) is not null);
    });

    [Test]
    public void AnObjectThatAViewHidesHasNoControlPointsThere()
    {
        Guid line = Line(-1, 0, 11, 0, 5, 4);
        Guid front = Wall(0, -2, 4, -2), behind = Wall(0, 2, 4, 2), across = Wall(8, -3, 8, 3);
        Guid door = Door(1, -2);
        foreach (string view in new[] { "Top", "Front" })
        {
            Show(view, new BoundingBox(-2, -4, -1, 12, 5, 4));
        }
        Activate("Front");
        Section(line, p => p.ToggleLive());
        bool[] Press(string view) => [.. new[] { front, door, behind, across }.Select(id =>
        {
            Select(id);
            return Pressable(view) > 0;
        })];
        Assert.That(Press("Front"), Is.EqualTo(new[] { false, false, true, true }));
        Assert.That(Press("Top"), Is.All.True, "another view");
        string before = State();
        Select(front);
        Type("_MoveObjectPoint");
        Assert.That(History, Does.Contain("This view hides the selected object"));
        Assert.That(State(), Is.EqualTo(before));
        Section(line, p => p.ToggleLive());
        // The same with a level and with a cut.
        On("Floor 1", (p, _) => p.AddLevel());
        Type("Floor 1", r => r.Visible = false);
        Assert.That(Press("Front"), Is.All.False);
        Type("Floor 1", r => r.Visible = true);
        Guid high = Make("_-Wall _Elevation 3 0,3 4,3 _Enter _Enter", ObjectKind.Wall);
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(Press("Front"), Is.All.True);
        Select(high);
        Assert.That((Pressable("Front"), Pressable("Top") > 0), Is.EqualTo((0, true)));
    }

    /// <summary>They are drawn above everything, so any yellow in the view is one of them.</summary>
    [Test]
    public void ControlPointsOfAHiddenObjectAreNotDrawn()
    {
        Guid line = Line(-1, 0, 11, 0, 5, 4);
        Guid front = Wall(1, -2, 4, -2);
        Show("Front", new BoundingBox(-2, -4, -1, 12, 5, 4));
        Select(front);
        Assert.That(HasYellow(), Is.True);
        Section(line, p => p.ToggleLive());
        Select(front);
        Assert.That(HasYellow(), Is.False);
        static bool HasYellow() => OnRhino.Get(() =>
        {
            RhinoView view = View("Front");
            Point2d at = view.ActiveViewport.WorldToClient(new Point3d(1, -2, 0));
            using System.Drawing.Bitmap picture = view.CaptureToBitmap(view.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
            IEnumerable<int> near = Enumerable.Range(-4, 9);
            return near.Any(x => near.Any(y => picture.GetPixel((int)at.X + x, (int)at.Y + y) is { R: > 200, B: < 100 }));
        });
    }

    [Test]
    public void ThePanelAndTheModelShowTheSameSection()
    {
        Guid ten = Line(0, 0, 4, 0, 2, 3, "S10"), two = Line(0, 5, 4, 5, 2, 8, "S2");
        InSections(p =>
        {
            Assert.That(p.Rows.Select(r => r.Reference), Is.EqualTo(new[] { "S2", "S10" }));
            p.ToggleLive();
            Assert.That(p.Message, Does.Contain("Select a section first"));
            p.Select(ten);
            Assert.That(Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id), Is.EqualTo(new[] { ten }));
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(two, true);
            p.Follow(null, EventArgs.Empty);
            Assert.That(p.Chosen?.Id, Is.EqualTo(two));
            p.ToggleLive();
            Assert.That(p.Rows.Select(r => r.Live.Length), Is.EqualTo(new[] { 1, 0 }));
        });
        OneAction(() => Section(two, p => p.Delete()));
        InSections(p => Assert.That(p.Rows.Single().Id, Is.EqualTo(ten)));
        Type("_-Sections");
        Assert.That(History, Does.Contain("S10"));
    }

    /// <summary>A section line, a live section and the panel.</summary>
    [Test]
    public void SectionsLookRight()
    {
        string? folder = Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 6,4 0,4 0,0 _Enter _Enter");
        Type("_-Wall _Style Partition_100_mm 3.5,0 3.5,4 _Enter _Enter");
        Type($"_-Door {DoorSize} 1.5,4 1.5,5 _Enter");
        Type($"_-Door {DoorSize} 3.5,2.8 4.5,2.8 _Enter");
        Type("_-Opening _Elevation 0.8 _Height 1.2 _Width 1.5 4.8,4 _Enter");
        AddBox(-0.175, -0.175, -0.3, 6.175, 4.175, 0);
        OnRhino.Do(() => Doc.Objects.AddSphere(new Sphere(new Point3d(5, 1.4, 1), 0.5)));
        Guid line = Line(-1, 1.5, 7, 1.5, 3, 5);
        Line(1, 5, 1, -1, 3, 2);
        void Save(string name, string view, string mode) => OnRhino.Do(() =>
        {
            using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(
                new System.Drawing.Size(1200, 800), DisplayModeDescription.FindByName(mode));
            picture.Save(Path.Combine(folder!, name + ".png"));
        });
        Show("Top", new BoundingBox(-2, -2, 0, 8, 6, 1));
        Save("line-plan", "Top", "Wireframe");
        Select(line);
        Save("line-selected", "Top", "Wireframe");
        Show("Perspective", new BoundingBox(-1, -1, 0, 7, 5, 3));
        Select();
        Save("line-3d", "Perspective", "Shaded");
        Section(line, p => p.ToggleLive());
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded", "Rendered", "Ghosted" })
        {
            Save($"live-3d-{mode.ToLowerInvariant()}", "Perspective", mode);
        }
        Section(line, p => p.Set());
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded", "Rendered", "Ghosted", "Technical", "Arctic" })
        {
            Save($"live-{mode.ToLowerInvariant()}", "Perspective", mode);
        }
        Select(Ids(ObjectKind.Wall)[0]);
        Save("live-selected", "Perspective", "Shaded");
        Eto.Forms.Form window = null!;
        OnRhino.Do(() =>
        {
            Models.Find(Doc)!.EditAsAction("Name", Core.Edits.Change(ObjectKind.Section, [line], "name", "Long section"));
            window = new Eto.Forms.Form { Title = "Sections", Content = new SectionsPanel(), ClientSize = new Eto.Drawing.Size(460, 280), ShowActivated = false };
            window.Show();
        });
        Thread.Sleep(1000);
        OnRhino.Do(() =>
        {
            ((SectionsPanel)window.Content).Select(line);
        });
        Thread.Sleep(500);
        OnRhino.Do(() =>
        {
            SavePanel(window, Path.Combine(folder!, "panel.png"));
            window.Close();
        });
    }
}
