using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.PlugIns;
using Command = Rhino.Commands.Command;

namespace CurvaLite.Tests;

/// <summary>The rules of docs/behaviour/11-windows.md, with Rhino's own commands.</summary>
public sealed class WindowTests : WindowsTest
{
    /// <summary>Two commands with one name would leave it to chance which one runs.</summary>
    [Test]
    public void NoPlugInOfRhinoHasACommandWithOneOfOurNames()
    {
        OnRhino.Do(() =>
        {
            PlugIn ours = PlugIn.Find(typeof(CurvaLitePlugIn).Assembly);
            string[] names = PlugIn.GetEnglishCommandNames(ours.Id);
            Assert.That(names, Does.Contain("Window").And.Contain("WindowStyles"));
            string[] others = [.. PlugIn.GetInstalledPlugIns().Keys.Where(id => id != ours.Id).SelectMany(PlugIn.GetEnglishCommandNames)];
            Assert.That(others, Has.Length.GreaterThan(100));
            Assert.That(names.Intersect(others, StringComparer.OrdinalIgnoreCase), Is.Empty);
            foreach (string name in names)
            {
                Assert.That(Command.GetCommandNames(true, false).Count(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)), Is.EqualTo(1), name);
                Assert.That(ours.GetCommands().Select(c => c.Id), Does.Contain(Command.LookupCommandId(name, true)), name);
            }
        });
    }

    [Test]
    public void AWindowSnapsIntoAWallAndCutsItsHole()
    {
        Guid wall = Wall(0, 0, 4, 0);
        // A wall thickness from its line is near enough.
        OneAction(() => Window(2, 0.29));
        Guid window = Ids(ObjectKind.Window).Single();
        Assert.That(Host(window), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - WindowOpening);
        AssertFrame(window, 1.4, 2.6, 0.9, 2.25);
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(window).Attributes.LayerIndex].FullPath), Is.EqualTo("Windows"));
        Assert.That(PartsOf(window, "Sash"), Has.Length.EqualTo(4));
        Assert.That(PartsOf(window, "Glazing"), Has.Length.EqualTo(1));
        Assert.That(PartsOf(window, "Sill"), Has.Length.EqualTo(2));
    }

    [Test]
    public void TheFirstOneStartsAtOneMetreAndTheNextKeepsTheTypedElevation()
    {
        Guid wall = Wall(0, 0, 8, 0);
        Assert.That(OnRhino.Get(() => SettingField.Starting(ObjectKind.Window)["elevation"]!.GetValue<double>()), Is.EqualTo(1));
        OneAction(() => Type($"_-Window {WindowSize} _Elevation=0.9 1,0 1,1 3,0 3,-1 _Elevation=1.2 5,0 5,1 _Enter"));
        Guid[] windows = [.. Ids(ObjectKind.Window).OrderBy(w => Frame(w).Min.X)];
        Assert.That(windows.Select(w => Frame(w).Min.Z), Is.EqualTo(new[] { 0.9 + Joint, 0.9 + Joint, 1.2 + Joint }).Within(1e-6));
        Assert.That(windows.Select(w => Setting(w, "opens_to")!.GetValue<string>()), Is.EqualTo(new[] { "left", "right", "left" }));
        AssertVolume(wall, (8 * 0.3 * 2.7) - (3 * WindowOpening));
    }

    [Test]
    public void AwayFromWallsItStandsFreeAndCutsNothing()
    {
        Guid wall = Wall(0, 0, 4, 0);
        // Its direction comes first, and then the side.
        Guid window = Make($"_-Window {WindowSize} _Elevation=0.9 2,3 3,3 2,4 _Enter", ObjectKind.Window);
        Assert.That(Setting(window, "opens_to")!.GetValue<string>(), Is.EqualTo("left"));
        Assert.That(Host(window), Is.Null);
        AssertVolume(wall, FourMetreWall);
        Select(window);
        OneAction(() => Type("_Move 2,3 2,0"));
        Assert.That(Host(window), Is.EqualTo(wall));
        AssertVolume(wall, FourMetreWall - WindowOpening);
    }

    [TestCase(0, "_Start", 1)]
    [TestCase(1, "_End", 1)]
    [TestCase(2, "_Start", -1)]
    [TestCase(3, "_End", -1)]
    public void TheSecondClickSetsTheSideItOpensTo(int way, string first, int side)
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0, $"_FirstLeaf={first}", side);
        Assert.That(Setting(window, "opens_to")!.GetValue<string>(), Is.EqualTo(Ways[way].OpensTo));
        Assert.That(Setting(window, "hinge")!.GetValue<string>(), Is.EqualTo(Ways[way].Hinge));
        // The inside board is the thin one, on the side it opens to.
        BoundingBox inside = PartsOf(window, "Sill").MinBy(s => s.Diagonal.Z);
        Assert.That(inside.Center.Y * Ways[way].Out, Is.GreaterThan(0.1));
    }

    [Test]
    public void ItHasTheControlPointsOfItsBaseAndItsOpeningSide()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(2, 0);
        Select(window);
        Handle[] shown = OnRhino.Get(() => Handles.Shown(Doc));
        Assert.That(shown.Select(h => h.Name), Is.EqualTo(new[] { "BaseLeft", "BaseCentre", "BaseRight", "OpeningSide" }));
        Assert.That(shown.Take(3).Select(h => Math.Round(h.Place.X, 6)), Is.EqualTo(new[] { 1.4, 2, 2.6 }));
        Assert.That(shown.Take(3).Select(h => Math.Round(h.Place.Z, 6)), Is.All.EqualTo(0.9));
        OneAction(() => Type("_MoveObjectPoint _BaseLeft 0.5,0"));
        AssertFrame(window, 0.5, 1.7, 0.9, 2.25);
        OneAction(() => Type("_MoveObjectPoint _BaseRight 5.5,0"));
        AssertFrame(window, 4.3, 5.5, 0.9, 2.25);
        OneAction(() => Type("_MoveObjectPoint _BaseCentre 3,0"));
        AssertFrame(window, 2.4, 3.6, 0.9, 2.25);
        AssertVolume(wall, (6 * 0.3 * 2.7) - WindowOpening);
        OneAction(() => Type("_MoveObjectPoint _OpeningSide 3,-1"));
        Assert.That(Setting(window, "opens_to")!.GetValue<string>(), Is.EqualTo("right"));
        OneAction(() => Type("_MoveObjectPoint _BaseCentre 3,4"));
        AssertVolume(wall, 6 * 0.3 * 2.7);
        Assert.That(Frame(window).Min.Z, Is.EqualTo(0.9 + Joint).Within(1e-6), "it keeps its height");
    }

    [Test]
    public void EverythingInTheTableOfDoorsIsTrueForWindows()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Window(2, 0);
        double hole = WindowOpening, whole = 6 * 0.3 * 2.7;
        Select(window);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertFrame(window, 2.4, 3.6, 0.9, 2.25);
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,3"));
        Assert.That(Frame(window).Center.Y, Is.EqualTo(3).Within(1e-6), "it goes along with its wall");
        Select(wall);
        OneAction(() => Type("_Rotate 0,3 90"));
        Assert.That(Frame(window).Center.Y, Is.EqualTo(6).Within(1e-6));
        Select(wall);
        OneAction(() => Type("_Rotate 0,3 -90"));
        Select(window);
        OneAction(() => Type("_Copy 0,0 -2,0 _Enter"));
        AssertVolume(wall, whole - (2 * hole));
        Select(window);
        OneAction(() => Type("_Delete"));
        AssertVolume(wall, whole - hole);
        Select(wall);
        OneAction(() => Type("_Delete"));
        Assert.That(Ids(ObjectKind.Window), Is.Empty);
    }

    [Test]
    public void AMirroredWindowIsItsMirrorImage()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Edit(Edits.AddStyle(Starting(TwoLeaves) with { Name = "Uneven", Leaves = ["side_start", "fixed"] }, ObjectKind.Window));
        Guid window = Window(1, 0, "_Style=Uneven");
        Guid plan = Plan(0, -2, 8, 2, 12, 0);
        Curve[] before = [.. Parts(plan, PartKind.Symbol).Cast<Curve>()];
        Assert.That(before, Is.Not.Empty);
        Select(wall, window);
        OneAction(() => Type("_Mirror _Copy=_No 4,0 4,1"));
        Select(plan);
        Type("_UpdateDrawings");
        foreach (Curve old in before)
        {
            Point3d middle = old.PointAtNormalizedLength(0.5);
            Assert.That(HasLine(plan, PartKind.Symbol, 8 - middle.X, middle.Y), $"the image of {middle}");
        }
        Assert.That(PartsOf(window, "Sash").Select(s => s.Center.X), Is.All.GreaterThan(7), "the leaf that opens is at the end now");
        // Rhino remembers the option for the next test.
        Select(window);
        Type("_Mirror _Copy=_Yes 4,0 4,1");
    }

    [Test]
    public void ThePanelChangesWindows()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid[] windows = [Window(1.5, 0), Window(4, 0)];
        string Shown(string key) => PanelTests.Shown(ObjectKind.Window, windows, key);
        void Set(Guid[] ids, string key, string typed) => OneAction(() => PanelTests.Change(ObjectKind.Window, ids, key, typed));
        Assert.That(SettingField.Of(ObjectKind.Window).Select(f => f.Key), Does.Not.Contain("cut_depth").And.Not.Contain("aperture")
            .And.Not.Contain("maximum_aperture"), "what does nothing is not shown");
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Window);
            page.Show(Doc, windows);
            Assert.That(((DropDown)page.Settings.Control("style")).Items.Select(i => i.Text), Is.EqualTo(new[] { OneLeaf, TwoLeaves, FixedPane }));
        });
        Assert.That(Shown("width"), Does.StartWith("(Automatic (1.2"));
        Assert.That(Shown("height"), Does.StartWith("(Automatic (1.35"));
        Set(windows, "width", "1 m");
        Set([windows[0]], "height", "0.8");
        AssertVolume(wall, (6 * 0.3 * 2.7) - (1 * 0.8 * 0.3) - (1 * 1.35 * 0.3));
        Set(windows, "width", "");
        Set([windows[0]], "height", "");
        AssertVolume(wall, (6 * 0.3 * 2.7) - (2 * WindowOpening));
        Set(windows, "style", TwoLeaves);
        Assert.That(PartsOf(windows[0], "Sash"), Has.Length.EqualTo(8));
        Set(windows, "opens_to", "Right");
        Set(windows, "hinge", "End");
        Set(windows, "alignment", "Exterior");
        Assert.That(Frame(windows[0]).Max.Y, Is.EqualTo(0.15).Within(1e-6));
        Set(windows, "horizontal_alignment", "Left");
        Set(windows, "vertical_alignment", "Top");
        Set(windows, "elevation", "2.4");
        Assert.That(Frame(windows[1]).Max.Z, Is.EqualTo(2.4 - Joint).Within(1e-6));
        Set(windows, "link_to_level", "No");
        Set(windows, "name", "Kitchen");
    }

    [Test]
    public void ThePreviewShowsTheWindowAndItsHole()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() =>
        {
            using PreviewConduit conduit = new(Doc);
            Guid id = Guid.NewGuid();
            conduit.Show(Edits.AddDoor(ObjectKind.Window, id, [2, 0, 0], null, null, SettingField.Starting(ObjectKind.Window)));
            Assert.That(conduit.Last!.Objects.Select(o => o.Id), Is.EquivalentTo(new[] { wall, id }));
            Assert.That(conduit.Last.Objects.Single(o => o.Id == id).Lines, Is.Not.Empty);
        });
        Assert.That(Ids(ObjectKind.Window), Is.Empty);
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        Wall(0, 0, 4, 0);
        OneAction(() => Type($"_Window {WindowSize} 2,0 2,1 _Enter"));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Assert.That(Ids(ObjectKind.Window), Has.Length.EqualTo(1));
    }

    [Test]
    public void ExplodingLeavesSolidsAndClosesTheHole()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        int parts = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(window)).InstanceDefinition.ObjectCount);
        Select(window);
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Window), Is.Empty);
        AssertVolume(wall, FourMetreWall);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Count()), Is.EqualTo(parts));
    }
}
