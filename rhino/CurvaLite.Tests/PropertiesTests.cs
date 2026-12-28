using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>The properties of an object and of its style: by command, and with a double-click.</summary>
public sealed class PropertiesTests : SlabsTest
{
    private static RhinoView Top() => OnRhino.Get(() =>
    {
        RhinoView top = Doc.Views.First(v => v.ActiveViewport.Name == "Top");
        Doc.Views.ActiveView = top;
        top.Maximized = true;
        top.ActiveViewport.ZoomBoundingBox(new BoundingBox(-2, -3, 0, 8, 5, 1));
        top.Redraw();
        return top;
    });

    [Test]
    public void AScriptHearsWhatIsSelectedAndItsStyle()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Select(wall);
        Type("_-ObjectProperties");
        Assert.That(History, Does.Contain("Wall: Outside wall 350 mm"));
        Type("_-StyleProperties");
        Assert.That(History, Does.Contain("Outside wall 350 mm:").And.Not.Contain("Wall 300"));
    }

    [Test]
    public void WithoutASelectionTheCommandsAskForAnObject()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Type($"_-ObjectProperties _SelID {wall}");
        Assert.That(History, Does.Contain("Wall: "));
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(wall).IsSelected(false)), Is.GreaterThan(0));
    }

    [Test]
    public void AKindWithoutStylesSaysSo()
    {
        Wall(0, 0, 4, 0);
        Select(Opening(1, 0));
        Type("_StyleProperties");
        Assert.That(History, Does.Contain("Opening styles cannot be changed yet."));
    }

    [Test]
    public void ADoubleClickShowsTheProperties()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() => Panels.ClosePanel(PanelIds.ObjectProperties));
        RhinoView top = Top();
        string before = State();
        Twice(top, new Point3d(1, 0.15, 0), 0);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Panels.IsPanelVisible(PanelIds.ObjectProperties)), Is.True);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { wall }));
        Assert.That(State(), Is.EqualTo(before));
    }

    [TestCase(4, TestName = "ShiftWithADoubleClickOpensTheStyle")]
    [TestCase(8, TestName = "CtrlWithADoubleClickOpensTheStyle")]
    public void Styled(int key)
    {
        Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        RhinoView top = Top();
        Twice(top, new Point3d(1, 0.175, 0), key);
        string? shown = null;
        for (int i = 0; i < 60 && shown is null; i++)
        {
            Thread.Sleep(100);
            shown = OnRhino.Now(() =>
            {
                if (Application.Instance.Windows.OfType<StylesDialog>().FirstOrDefault(w => w.Visible) is not { } window)
                {
                    return null;
                }
                string? name = window.Chosen?.Name;
                window.Close(false);
                return name;
            });
        }
        Assert.That(shown, Is.EqualTo("Outside wall 350 mm"));
    }

    [Test]
    public void TwoSlowClicksAreNoDoubleClick()
    {
        Wall(0, 0, 4, 0);
        OnRhino.Do(() => Panels.ClosePanel(PanelIds.ObjectProperties));
        RhinoView top = Top();
        System.Drawing.Point at = MouseMessages.Pixel(top, new Point3d(1, 0.15, 0));
        MouseMessages.Drag(top, at, at);
        Thread.Sleep(1000);
        MouseMessages.Drag(top, at, at);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Panels.IsPanelVisible(PanelIds.ObjectProperties)), Is.False);
    }

    [Test]
    public void ADoubleClickOnSomethingElseIsLeftToRhino()
    {
        Wall(0, 0, 4, 0);
        Guid line = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 3, 0), new Point3d(4, 3, 0)));
        RhinoView top = Top();
        Twice(top, new Point3d(1, 3, 0), 4);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<StylesDialog>().Count(w => w.Visible)), Is.Zero);
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(line)), Is.Not.Null);
    }

    private static void Twice(RhinoView view, Point3d at, int keys) => MouseMessages.DoubleClick(view, MouseMessages.Pixel(view, at), keys);

    /// <summary>Rhino's panel opens on its own Object page, so the command has to go to ours.</summary>
    [TestCase("_-Wall 0,0 4,0 _Enter _Enter", "Wall")]
    [TestCase("_-CurtainWall 0,0 4,0 _Enter", "CurtainWall")]
    [TestCase("_-Roof 0,0 6,4 _Enter", "Roof")]
    public void TheCommandShowsOurPage(string macro, string named)
    {
        ObjectKind kind = Enum.Parse<ObjectKind>(named);
        Select(Make(macro, kind));
        OnRhino.Do(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_PropertiesPage _Object", false));
        Assert.That(OnRhino.Get(() => SettingsPage.OnTop), Is.Null);
        OnRhino.Do(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_ObjectProperties", false));
        Assert.That(OnRhino.Now(() => Rhino.Commands.Command.InCommand()), Is.False, "it asks for nothing more");
        AssertOnTop(kind);
    }

    /// <summary>A panel that was closed gets the pages of the object a moment later.</summary>
    [Test]
    public void TheCommandShowsOurPageAlsoWhenThePanelWasClosed()
    {
        Select(Make("_-Wall 0,0 4,0 _Enter _Enter", ObjectKind.Wall));
        OnRhino.Do(() => Panels.ClosePanel(PanelIds.ObjectProperties));
        OnRhino.WaitUntilIdle();
        OnRhino.Do(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_ObjectProperties", false));
        AssertOnTop(ObjectKind.Wall);
    }

    private static void AssertOnTop(ObjectKind kind)
    {
        for (int i = 0; i < 12 && OnRhino.Get(() => SettingsPage.OnTop) != kind; i++)
        {
            Thread.Sleep(250);
        }
        Assert.That(OnRhino.Get(() => SettingsPage.OnTop), Is.EqualTo(kind));
    }
}
