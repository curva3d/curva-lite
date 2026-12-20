using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The mouse selects only what can be seen, as it does with a clipping plane object of Rhino.</summary>
public sealed class PickVisibleTests : LevelsTest
{
    private readonly Dictionary<Guid, char> names = [];

    /// <summary>
    /// Floors at 0 and 3 m. Lower case is on the first, upper case on the second and T, X and L go through both. A to L are
    /// plain objects, and w, W and X are walls.
    /// </summary>
    [SetUp]
    public void MakeObjects()
    {
        On("Floor 1", (p, _) => p.AddLevel());
        WithoutOffsets();
        names.Clear();
        names[AddBox(0, 0, 1, 2)] = 'a';
        names[AddBox(2, 0, 4, 6)] = 'A';
        names[AddBox(4, 0, 1, 6)] = 'T';
        names[OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(6, 0, 1), new Point3d(6, 0, 6)))] = 'L';
        names[Wall(7, 1, 1)] = 'w';
        names[Wall(9, 4, 2)] = 'W';
        names[Wall(11, 1, 5)] = 'X';
    }

    private static Guid AddBox(double x, double y, double low, double high) =>
        OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(x, y, low, x + 1, y + 1, high))));

    private Guid Wall(double x, double elevation, double height) => Make(
        $"_-Wall _Elevation {Text(elevation)} _Height {Text(height)} {Text(x)},0.5 {Text(x + 1)},0.5 _Enter _Enter", ObjectKind.Wall);

    private static RhinoView Look(string name, string mode) => OnRhino.Get(() =>
    {
        RhinoView view = View(name);
        Doc.Views.ActiveView = view;
        view.Maximized = true;
        view.ActiveViewport.DisplayMode = DisplayModeDescription.FindByName(mode);
        view.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, 0, 13.5, 3, 7));
        view.Redraw();
        return view;
    });

    private string Selected() => OnRhino.Get(() =>
        string.Concat(Doc.Objects.GetSelectedObjects(false, false).Select(o => names.GetValueOrDefault(o.Id, '?')).Order()));

    private string Click(RhinoView view, Point3d at, int keys = 0)
    {
        System.Drawing.Point place = MouseMessages.Pixel(view, at);
        MouseMessages.Drag(view, place, place, keys);
        return Selected();
    }

    private string Drag(RhinoView view, System.Drawing.Point from, System.Drawing.Point to, int keys = 0)
    {
        MouseMessages.Drag(view, from, to, keys);
        return Selected();
    }

    private static void Nothing() => OnRhino.Do(() => Doc.Objects.UnselectAll());

    /// <summary>What every click and rectangle selects, one in a line.</summary>
    private string Everything(RhinoView view)
    {
        List<string> said = [];
        foreach ((Guid id, char name) in names.OrderBy(n => n.Value))
        {
            BoundingBox box = Box(id);
            foreach (double z in new[] { 1.5, 5 }.Where(z => z > box.Min.Z && z < box.Max.Z))
            {
                Nothing();
                said.Add($"{name} at {z}: {Click(view, new Point3d(box.Min.X, box.Min.Y, z))}");
            }
        }
        System.Drawing.Size size = OnRhino.Get(() => view.ActiveViewport.Size);
        int Height(double z) => MouseMessages.Pixel(view, new Point3d(0, 0, z)).Y;
        (int left, int right, int top, int bottom) = (3, size.Width - 4, 3, size.Height - 4);
        foreach ((string name, int high, int low) in new[]
            { ("all", top, bottom), ("the lower part", Height(3.3), bottom), ("the upper part", top, Height(3.6)), ("the middle", Height(5.2), Height(1.3)) })
        {
            Nothing();
            said.Add($"window, {name}: {Drag(view, new(left, high), new(right, low))}");
            Nothing();
            said.Add($"crossing, {name}: {Drag(view, new(right, low), new(left, high))}");
        }
        return string.Join("\n", said);
    }

    [TestCase("Front", "Wireframe", false)]
    [TestCase("Front", "Shaded", true)]
    [TestCase("Perspective", "Wireframe", true)]
    [TestCase("Perspective", "Shaded", false)]
    public void ItIsAsWithAClippingPlaneOfRhino(string name, string mode, bool isCut)
    {
        RhinoView view = Look(name, mode);
        if (isCut)
        {
            Type("Floor 1", r => r.CutPlaneHeight = "2.9");
        }
        Guid plane = OnRhino.Get(() => Doc.Objects.AddClippingPlane(
            new Plane(new Point3d(-50, 0, isCut ? 2.9 : 3), -Vector3d.ZAxis), 0.1, 0.1, view.ActiveViewportID));
        Look(name, mode);
        string expected = Everything(view);
        OnRhino.Do(() => Doc.Objects.Delete(plane, true));
        if (isCut)
        {
            On("Floor 1", (p, _) => p.ToggleCut());
        }
        else
        {
            Type("Floor 2", r => r.Visible = false);
        }
        string before = State();
        OnRhino.Do(() => Doc.Modified = false);
        Look(name, mode);
        string found = Everything(view);
        TestContext.Out.WriteLine(expected);
        Assert.That(found, Is.EqualTo(expected));
        Assert.That(expected, Does.Contain("A at 5: \n").And.Contain("a at 1.5: a"));
        Assert.That((State(), OnRhino.Get(() => Doc.Modified)), Is.EqualTo((before, false)));
        Assert.That(OnRhino.Get(() => Doc.Objects.All(o => o.IsNormal)), Is.True);
    }

    /// <summary>Other kinds of plain objects that go through the cut, each with its own column.</summary>
    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    public void EveryKindOfObjectIsAsWithAClippingPlaneOfRhino(string mode)
    {
        names.Clear();
        OnRhino.Do(() =>
        {
            Doc.Objects.Clear();
            Box At(double x) => new(new BoundingBox(x, 0, 1, x + 0.8, 1, 6));
            names[Doc.Objects.AddMesh(Mesh.CreateFromBox(At(0), 1, 1, 1))] = 'm';
            // No SubD: with a clipping plane, Rhino leaves one out of a crossing that is all around it.
            names[Doc.Objects.AddExtrusion(Extrusion.CreateBoxExtrusion(At(4)))] = 'e';
            names[Doc.Objects.AddCircle(new Circle(new Plane(new Point3d(6.5, 0, 3.5), Vector3d.XAxis, Vector3d.ZAxis), 0.9))] = 'c';
            names[Doc.Objects.AddPointCloud([new Point3d(8, 0, 1.5), new Point3d(8, 0, 5)])] = 'p';
            names[Doc.Objects.AddSphere(new Sphere(new Point3d(10, 0, 3), 0.8))] = 'b';
            names[Doc.Objects.AddPoint(new Point3d(12, 0, 5))] = 'P';
            names[Doc.Objects.AddPoint(new Point3d(12, 0, 1.5))] = 'q';
        });
        RhinoView view = Look("Front", mode);
        string Rectangles()
        {
            List<string> said = [];
            foreach ((double low, double high) in new[] { (0.5, 1.7), (2.2, 2.6), (3.2, 5.5), (2.8, 5.5), (0.5, 6.5) })
            {
                System.Drawing.Point a = MouseMessages.Pixel(view, new Point3d(-0.9, 0, high)), b = MouseMessages.Pixel(view, new Point3d(13, 0, low));
                Nothing();
                said.Add($"window {low} to {high}: {Drag(view, a, b)}");
                Nothing();
                said.Add($"crossing {low} to {high}: {Drag(view, b, a)}");
            }
            // In the middle of a face, where no edge is.
            foreach (double x in new[] { 0.2, 4.2, 9.8 })
            {
                foreach (double z in new[] { 2.5, 3.4 })
                {
                    Nothing();
                    System.Drawing.Point a = MouseMessages.Pixel(view, new Point3d(x, 0, z)), b = MouseMessages.Pixel(view, new Point3d(x + 0.1, 0, z + 0.1));
                    said.Add($"crossing in a face at {x}, {z}: {Drag(view, b, a)}");
                    Nothing();
                    said.Add($"click in a face at {x}, {z}: {Click(view, new Point3d(x, 0, z))}");
                }
            }
            return string.Join("\n", said);
        }
        Guid plane = OnRhino.Get(() => Doc.Objects.AddClippingPlane(
            new Plane(new Point3d(-50, 0, 3), -Vector3d.ZAxis), 0.1, 0.1, view.ActiveViewportID));
        Look("Front", mode);
        string expected = Rectangles();
        OnRhino.Do(() => Doc.Objects.Delete(plane, true));
        Type("Floor 2", r => r.Visible = false);
        Look("Front", mode);
        string found = Rectangles();
        TestContext.Out.WriteLine(expected);
        Assert.That(found, Is.EqualTo(expected));
    }

    /// <summary>The upper walls and boxes stand exactly on the lower ones, so their edges are in the same place.</summary>
    [TestCase("Wireframe")]
    [TestCase("Shaded")]
    public void AClickReachesWhatIsBehindAndBelow(string mode)
    {
        On("Floor 2", (p, _) => p.AddLevel());
        WithoutOffsets();
        names.Clear();
        OnRhino.Do(() => Doc.Objects.Clear());
        names[AddBox(0, 0, 0, 3)] = 'a';
        names[AddBox(0, 0, 3, 6)] = 'B';
        names[AddBox(0, 0, 6, 9)] = 'c';
        names[Wall(4, 0, 3)] = 'w';
        names[Wall(4, 3, 3)] = 'W';
        names[AddBox(8, 0, 3, 6)] = 'H';
        Guid lowest = names.First(n => n.Value == 'w').Key;
        (double x, double y) = (Box(lowest).Min.X, Box(lowest).Min.Y);
        RhinoView top = Look("Top", mode);
        Show("Floor 2", false);
        Show("Floor 3", false);
        Assert.That(Click(top, new Point3d(0, 0.4, 0)), Is.EqualTo("a"));
        Assert.That(Click(top, new Point3d(x, y + 0.1, 0)), Is.EqualTo("w"));
        Assert.That(Click(top, new Point3d(8, 0.4, 0)), Is.Empty);
        Show("Floor 3", true);
        Assert.That(Click(top, new Point3d(0, 0.4, 0)), Is.EqualTo("c"), "the nearest of what can be seen");
        Assert.That(Click(top, new Point3d(x, y + 0.1, 0)), Is.EqualTo("w"));
        Show("Floor 1", false);
        Show("Floor 3", false);
        Show("Floor 2", true);
        Assert.That((Click(top, new Point3d(0, 0.4, 0)), Click(top, new Point3d(x, y + 0.1, 0))), Is.EqualTo(("B", "W")));
        Show("Floor 1", true);
        Show("Floor 2", false);
        foreach (string name in new[] { "Front", "Perspective" })
        {
            RhinoView view = Look(name, mode);
            foreach (string level in new[] { "Floor 2", "Floor 3" })
            {
                Show(level, false);
            }
            Assert.That(Click(view, new Point3d(0.4, 0, 3)), Is.EqualTo("a"), name);
            Assert.That(Click(view, new Point3d(x + 0.4, y, 3)), Is.EqualTo("w"), name);
            Assert.That(Click(view, new Point3d(0.4, 0, 6)), Is.Empty, name);
            Assert.That(Click(view, new Point3d(8.4, 0, 3)), Is.Empty, name);
        }
    }

    /// <summary>A hidden box stands exactly on a lower one, so its face is in front. What shows is the top of the lower one.</summary>
    [Test]
    public void AClickOnAFaceTakesTheOneThatCanBeSeen()
    {
        On("Floor 2", (p, _) => p.AddLevel());
        WithoutOffsets();
        names.Clear();
        OnRhino.Do(() => Doc.Objects.Clear());
        Guid low = AddBox(0, 0, 0, 2.9);
        names[low] = 'a';
        names[AddBox(0, 0, 3, 6)] = 'B';
        names[AddBox(3, 0, 3, 6)] = 'H';
        RhinoView top = Look("Top", "Shaded");
        Show("Floor 2", false);
        Point3d face = new(0.5, 0.5, 0);
        Assert.That(Click(top, face), Is.EqualTo("a"));
        Assert.That(Click(top, new Point3d(3.5, 0.5, 0)), Is.Empty);
        Nothing();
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
        System.Drawing.Point at = MouseMessages.Pixel(top, face);
        MouseMessages.Drag(top, at, at);
        Press("");
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => names.Keys.Where(n => Doc.Objects.FindId(n).IsHidden).ToArray()), Is.EqualTo(new[] { low }));
    }

    [Test]
    public void ShiftCtrlAndGroupsWorkAsInRhino()
    {
        RhinoView view = Look("Front", "Wireframe");
        Show("Floor 2", false);
        Point3d a = new(0, 0, 1.5), hidden = new(2, 0, 5), tall = new(4, 0, 1.5);
        Assert.That(Click(view, a), Is.EqualTo("a"));
        Assert.That(Click(view, hidden, 4), Is.EqualTo("a"), "Shift and nothing there");
        Assert.That(Click(view, tall, 4), Is.EqualTo("Ta"));
        Assert.That(Click(view, a, 8), Is.EqualTo("T"));
        Assert.That(Click(view, hidden), Is.Empty);
        // What was selected elsewhere is not taken away by a rectangle over it.
        OnRhino.Do(() => Doc.Objects.Select(names.First(n => n.Value == 'A').Key));
        System.Drawing.Point from = MouseMessages.Pixel(view, new Point3d(12.8, 0, 6.5)), to = MouseMessages.Pixel(view, new Point3d(-0.5, 0, 0.5));
        Assert.That(Drag(view, from, to, 8), Is.EqualTo("A"));
        OnRhino.Do(() => Doc.Groups.Add(names.Where(n => n.Value is 'a' or 'A').Select(n => n.Key)));
        Assert.That(Click(view, a), Is.EqualTo("Aa"));
        Nothing();
        // A rectangle can start on something hidden.
        Assert.That(Drag(view, MouseMessages.Pixel(view, hidden), MouseMessages.Pixel(view, new Point3d(-0.5, 0, 0.5))), Is.EqualTo("Aa"));
    }

    /// <summary>A selected object moves when it is dragged, at its visible part only.</summary>
    [TestCase("Front", "Wireframe")]
    [TestCase("Front", "Shaded")]
    [TestCase("Perspective", "Wireframe")]
    public void OnlyWhatCanBeSeenCanBeDragged(string name, string mode)
    {
        bool grid = Rhino.ApplicationSettings.ModelAidSettings.GridSnap, gumball = Rhino.ApplicationSettings.ModelAidSettings.AutoGumballEnabled;
        OnRhino.Do(() => (Rhino.ApplicationSettings.ModelAidSettings.GridSnap, Rhino.ApplicationSettings.ModelAidSettings.AutoGumballEnabled) = (false, false));
        try
        {
            RhinoView view = Look(name, mode);
            Show("Floor 2", false);
            Guid tall = names.First(n => n.Value == 'T').Key, above = names.First(n => n.Value == 'A').Key;
            Click(view, new Point3d(4, 0, 1.5));
            System.Drawing.Point from = MouseMessages.Pixel(view, new Point3d(4, 0, 1.5));
            MouseMessages.Drag(view, from, new(from.X + 60, from.Y));
            Assert.That(Box(tall).Min.X, Is.GreaterThan(4.1));
            Nothing();
            OnRhino.Do(() => Doc.Objects.Select(above));
            from = MouseMessages.Pixel(view, new Point3d(2, 0, 5));
            MouseMessages.Drag(view, from, new(from.X + 60, from.Y));
            Assert.That(Box(above).Min.X, Is.EqualTo(2).Within(1e-9));
        }
        finally
        {
            OnRhino.Do(() => (Rhino.ApplicationSettings.ModelAidSettings.GridSnap, Rhino.ApplicationSettings.ModelAidSettings.AutoGumballEnabled) = (grid, gumball));
        }
    }

    [Test]
    public void OtherWaysToSelectStayAsTheyAre()
    {
        RhinoView view = Look("Front", "Wireframe");
        Type("_SelLast");
        string last = Selected();
        Assert.That(last, Has.Length.EqualTo(1));
        Show("Floor 2", false);
        string all = string.Concat(names.Values.Order());
        Type("_SelAll");
        Assert.That(Selected(), Is.EqualTo(all));
        Type("_SelNone");
        Show("Floor 1", false);
        Type("_SelLast");
        Assert.That(Selected(), Is.EqualTo(last));
        Show("Floor 1", true);
        Type($"_SelNone _SelId {names.First(n => n.Value == 'A').Key} _Enter");
        Assert.That(Selected(), Is.EqualTo("A"));
        Nothing();
        RhinoView other = Look("Perspective", "Wireframe");
        Assert.That(Click(other, new Point3d(2, 0, 5)), Is.EqualTo("A"));
        Nothing();
        System.Drawing.Size size = OnRhino.Get(() => other.ActiveViewport.Size);
        Assert.That(Drag(other, new(size.Width - 4, size.Height - 4), new(3, 3)), Is.EqualTo(all));
        Assert.That(view.ActiveViewport.Name, Is.EqualTo("Front"));
    }

    /// <summary>What Rhino is set to, and how deep the view reaches, is back after the press.</summary>
    [Test]
    public void NothingIsLeftBehind()
    {
        RhinoView view = Look("Top", "Wireframe");
        Show("Floor 2", false);
        static string Filter() => OnRhino.Get(() =>
        {
            Rhino.ApplicationSettings.SelectionFilterSettingsState now = Rhino.ApplicationSettings.SelectionFilterSettings.GetCurrentState();
            return $"{now.Enabled} {now.GlobalGeometryFilter} {now.OneShotGeometryFilter} {now.SubObjectSelect}";
        });
        (double, double) Depth() => OnRhino.Get(() =>
        {
            view.ActiveViewport.GetFrustumNearPlane(out Plane near);
            view.ActiveViewport.GetFrustumFarPlane(out Plane far);
            return (Math.Round(near.OriginZ, 3), Math.Round(far.OriginZ, 3));
        });
        string before = Filter();
        Click(view, new Point3d(4, 0.4, 0));
        Click(view, new Point3d(2, 0.4, 0));
        Assert.That(Filter(), Is.EqualTo(before));
        (double near, double far) = Depth();
        Assert.That((near > 6, far < 1), Is.EqualTo((true, true)), $"{near} {far}");
    }

    [TestCase("Top", "Wireframe")]
    [TestCase("Front", "Wireframe")]
    [TestCase("Top", "Shaded")]
    [TestCase("Front", "Shaded")]
    public void ACommandThatAsksForObjectsDoesNotGetHiddenOnes(string name, string mode)
    {
        bool isPlan = name == "Top";
        RhinoView view = Look(name, mode);
        Show("Floor 2", false);
        System.Drawing.Point At(double x, double z) => MouseMessages.Pixel(view, isPlan ? new Point3d(x, z / 10, 0) : new Point3d(x, 0, z));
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
        foreach (System.Drawing.Point at in new[] { At(2, 5), At(0, 1.5), At(4, 1.5) })
        {
            MouseMessages.Drag(view, at, at);
        }
        if (isPlan)
        {
            MouseMessages.Drag(view, At(13.2, 20), At(6.5, -5));
        }
        else
        {
            MouseMessages.Drag(view, At(8.5, 6.5), At(6.5, 0.5));
            MouseMessages.Drag(view, At(13.2, 2.5), At(10.5, 0.5));
        }
        Press("");
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => string.Concat(names.Where(n => Doc.Objects.FindId(n.Key).IsHidden).Select(n => n.Value).Order())), Is.EqualTo("TXaw"));
    }

    [Test]
    public void ADoorTakesAWallThatCanBeSeen()
    {
        OnRhino.Do(() => Doc.Objects.Clear());
        names.Clear();
        Guid low = Make("_-Wall _Elevation 0 _Height 3 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Guid high = Make("_-Wall _Elevation 3 _Height 3 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Look("Top", "Wireframe");
        Assert.That(Host(Door(1, 0)), Is.EqualTo(low));
        Show("Floor 1", false);
        Guid door = Door(2, 0);
        Assert.That(Host(door), Is.EqualTo(high));
        Guid alone = Make("_-Wall _Elevation 0 _Height 3 0,5 4,5 _Enter _Enter", ObjectKind.Wall);
        Guid free = Make($"_-Door {DoorSize} 2,5 2,7 0,5 _Enter", ObjectKind.Door);
        Assert.That(Host(free), Is.Null, "its wall is hidden");
        Show("Floor 1", true);
        Assert.That(Host(Make($"_-Opening {OpeningSize} 1,5 _Enter", ObjectKind.Opening)), Is.EqualTo(alone));
    }

    [Test]
    public void ABuildingHasNoSwitchesInThePanel() => InPanel(p =>
    {
        using Eto.Forms.CheckBox box = new();
        foreach (UI.LevelRow row in p.Rows)
        {
            UI.LevelsPanel.Show(box, row, r => r.Visible);
            Assert.That((box.Visible, box.Checked), Is.EqualTo((row.Level is not null, (bool?)(row.Level is not null))));
        }
    });

    [Test]
    public void AClickInALargeModelIsFast()
    {
        OnRhino.Do(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                Doc.Objects.AddBox(new Box(new BoundingBox(i % 40, 5 + (i / 40), i % 2 * 3, (i % 40) + 0.8, 5.8 + (i / 40), 3 + (i % 2 * 3))));
            }
        });
        RhinoView view = Look("Top", "Wireframe");
        double Time()
        {
            System.Drawing.Point at = MouseMessages.Pixel(view, new Point3d(4, 0.4, 0));
            double best = double.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                MouseMessages.Drag(view, at, at);
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
            }
            return best;
        }
        double all = Time();
        Show("Floor 2", false);
        double hidden = Time();
        TestContext.Out.WriteLine($"A click among 1000 boxes takes {hidden - all:0.0} ms more with a hidden level");
        Assert.That(hidden - all, Is.LessThan(50));
    }

    private static void Show(string floor, bool isOn) => Type(floor, r => r.Visible = isOn);
}
