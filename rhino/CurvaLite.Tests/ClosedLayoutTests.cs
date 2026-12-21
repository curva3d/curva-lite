using NUnit.Framework;
using Rhino;
using Rhino.Display;

namespace CurvaLite.Tests;

/// <summary>
/// Drawing after a layout closes. Rhino has no active view then when the plug-in loaded together with it, so these tests only
/// say something with a package: tools/test-rhino.ps1 -Packaged.
/// </summary>
public sealed class ClosedLayoutTests : SectionsTest
{
    private static void Layout() => OnRhino.Do(() =>
    {
        RhinoPageView page = Doc.Views.AddPageView("Plan", 297, 210);
        Doc.Views.ActiveView = page;
        page.SetPageAsActive();
    });

    private void AssertDrawing()
    {
        Assert.That(OnRhino.Get(() => Doc.Views.ActiveView is { } view and not RhinoPageView && view.ActiveViewport.Name == "Perspective"), Is.True);
        Type("_-SectionLine 0,0 4,0 _Enter 2,3 _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Section), Has.Length.EqualTo(1), History);
        Wall(0, 5, 4, 5);
        int before = OnRhino.Get(() => Doc.Objects.Count);
        Type("_Line 0,0 1,0");
        Assert.That(OnRhino.Get(() => Doc.Objects.Count), Is.EqualTo(before + 1), "Rhino's own commands");
    }

    [Test]
    public void AfterTheUserClosesALayoutCommandsStillAskForPoints()
    {
        Layout();
        Type("_-CloseViewport _Enter");
        AssertDrawing();
    }

    [Test]
    public void AfterAScriptClosesALayoutCommandsStillAskForPoints()
    {
        Layout();
        OnRhino.Do(() => Doc.Views.ActiveView.Close());
        AssertDrawing();
    }

    [Test]
    public void AScriptCanCloseALayoutAndDrawAtOnce()
    {
        Layout();
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView.Close();
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_-SectionLine 0,0 4,0 _Enter 2,3 _Enter", true);
        });
        Assert.That(Ids(ObjectKind.Section), Has.Length.EqualTo(1));
    }
}
