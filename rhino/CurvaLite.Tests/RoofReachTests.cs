using CurvaLite.Core;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>What reaches a roof from outside: a guide, a double-click, and the commands for properties and style.</summary>
public sealed class RoofReachTests : GuidesTest
{
    private Guid Roof(double x1, double y1, double x2, double y2, string options = "") =>
        Make($"_-Roof {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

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
    public void AGuideHoldsAnEdgeOfARoofUnlessItsStyleLetsItGo()
    {
        Guid guide = Guide(0, -1, 0, 7);
        Guid roof = Roof(0, 0, 5, 4);
        MoveWithRhino([guide], 2);
        BoundingBox box = Box(roof);
        Assert.That((box.Min.X, box.Max.X), Is.EqualTo((2.0, 5.0)).Within(1e-5), "the edge on the guide went with it");
        Assert.That(Volume(roof), Is.GreaterThan(0));
        GuideStyle start = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).Single());
        Edit(Edits.AddStyle(start with { Name = "No roofs", Holds = start.Holds with { Roofs = false } }, ObjectKind.Guide));
        PanelTests.Change(ObjectKind.Guide, [guide], "style", "No roofs");
        MoveWithRhino([guide], 2);
        Assert.That(Box(roof).Min.X, Is.EqualTo(2.0).Within(1e-5), "a style without roofs leaves it");
        AssertRight();
    }

    [Test]
    public void TheWindowOfGuideStylesHasASwitchForRoofs()
    {
        InWindow(ObjectKind.Guide, draft => new GuidesDialog(Doc, draft), (w, _) =>
        {
            w.Type("roofs", "No");
            Assert.That(w.Message, Is.Empty);
        });
        GuideStyle style = OnRhino.Get(() => (GuideStyle)StyleStore.AllOf(Doc, ObjectKind.Guide).First());
        Assert.That(style.Holds.Roofs, Is.False);
    }

    [Test]
    public void TheCommandsForPropertiesAndStyleTakeARoofWithOrWithoutASelection()
    {
        Guid roof = Roof(0, 0, 6, 4);
        Select(roof);
        Type("_-ObjectProperties");
        Assert.That(History, Does.Contain("Roof: "));
        Type("_-StyleProperties");
        Assert.That(History, Does.Contain($"{Setting(roof, "style")!.GetValue<string>()}:"));
        Select();
        Type($"_-ObjectProperties _SelID {roof}");
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(roof).IsSelected(false)), Is.GreaterThan(0));
    }

    [Test]
    public void ADoubleClickOnARoofShowsItsProperties()
    {
        Guid roof = Roof(0, 0, 6, 4);
        OnRhino.Do(() => Panels.ClosePanel(PanelIds.ObjectProperties));
        RhinoView top = Top();
        MouseMessages.DoubleClick(top, MouseMessages.Pixel(top, new Point3d(3, 0, 0)), 0);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Panels.IsPanelVisible(PanelIds.ObjectProperties)), Is.True);
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { roof }));
    }

    [TestCase(4, TestName = "ShiftWithADoubleClickOnARoofOpensItsStyle")]
    public void StyleOfARoof(int key)
    {
        Guid roof = Roof(0, 0, 6, 4);
        string style = Setting(roof, "style")!.GetValue<string>();
        RhinoView top = Top();
        MouseMessages.DoubleClick(top, MouseMessages.Pixel(top, new Point3d(3, 0, 0)), key);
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
        Assert.That(shown, Is.EqualTo(style));
    }

    [Test]
    public void AMirrorImageOfAShedRoofRisesToTheMirroredSide()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _Shed _Slope 30");
        Assert.That(Setting(roof, "rise_direction")!.GetValue<double>(), Is.EqualTo(90).Within(1e-9));
        Select(roof);
        Type("_Mirror _Copy=_Yes 0,0 0,1");
        Guid image = Ids(ObjectKind.Roof).Single(i => i != roof);
        Assert.That(Setting(image, "rise_direction")!.GetValue<double>(), Is.EqualTo(270).Within(1e-9));
        BoundingBox box = Box(image);
        Assert.That((box.Min.X, box.Max.X, box.Max.Z), Is.EqualTo((-10.0, 0.0, 6 * Math.Tan(Math.PI / 6))).Within(1e-4));
        AssertRight();
    }
}
