using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>Where Curva Lite's panels open, and which copy of the insert panel commands use.</summary>
public sealed class PanelPlaceTests : GuidesTest
{
    private static void Close(Type panel) => OnRhino.Do(() => Panels.ClosePanel(panel.GUID));

    /// <summary>Rhino itself opens a new panel as a small loose window in a corner.</summary>
    [TestCase(typeof(LevelsPanel))]
    [TestCase(typeof(TablesPanel))]
    [TestCase(typeof(InsertPanel))]
    public void TheFirstTimeAPanelOpensBesideThoseOfRhino(Type panel)
    {
        Close(panel);
        OnRhino.Do(() =>
        {
            Panels.OpenPanel(PanelIds.Layers);
            Places.Forget(panel);
            Places.OpenPanel(panel);
        });
        OnRhino.WaitUntilIdle();
        try
        {
            (Guid[] own, Guid[] beside) = OnRhino.Get(() => (Panels.PanelDockBars(panel.GUID),
                new[] { PanelIds.ObjectProperties, PanelIds.Layers, PanelIds.Display }.SelectMany(Panels.PanelDockBars).ToArray()));
            Assert.That(OnRhino.Get(() => Panels.IsPanelVisible(panel.GUID)), Is.True);
            Assert.That(own.Intersect(beside), Is.Not.Empty);
        }
        finally
        {
            Close(panel);
        }
    }

    /// <summary>Rhino makes another copy of a panel that was closed. The settings went to the copy that nobody sees.</summary>
    [Test]
    public void ThePanelThatIsClosedAndOpenedAgainShowsTheSettings([Values] bool isFirstTime)
    {
        Wall(0, 0, 4, 0);
        if (isFirstTime)
        {
            Close(typeof(InsertPanel));
            OnRhino.Do(() => Places.Forget(typeof(InsertPanel)));
        }
        try
        {
            for (int i = 0; i < 3; i++)
            {
                Close(typeof(InsertPanel));
                OnRhino.WaitUntilIdle();
                // The button Dock is in the window of a command.
                OnRhino.StartCommand("_Wall");
                OnRhino.Now(() =>
                {
                    Places.OpenPanel(typeof(InsertPanel));
                    return 0;
                });
                Thread.Sleep(500);
                OnRhino.StopCommand();
                OnRhino.WaitUntilIdle();
                InsertPanel shown = OnRhino.Get(() => InsertPanel.Open!);
                Assert.That(shown, Is.Not.Null);
                OnRhino.StartCommand("_FloorSlab");
                (int forms, InsertPanel? open, bool isInside, int copies) = OnRhino.Now(() => (
                    Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible), InsertPanel.Open,
                    shown.Inside == InsertWindow.Current!.View, Panels.GetPanels<InsertPanel>(Doc)?.Length ?? 0));
                OnRhino.StopCommand();
                Assert.That((forms, open == shown, isInside), Is.EqualTo((0, true, true)), $"time {i + 1}, {copies} copies");
                TestContext.Out.WriteLine($"time {i + 1}: {copies} copies");
            }
        }
        finally
        {
            Close(typeof(InsertPanel));
        }
    }

    [Test]
    public void ATableIsNotPutInTheModelWhileACommandRuns()
    {
        using TablesPanel panel = OnRhino.Get(() => new TablesPanel());
        OnRhino.Do(() =>
        {
            panel.Follow(null, EventArgs.Empty);
            panel.New();
        });
        OnRhino.StartCommand("_Wall");
        OnRhino.Now(() =>
        {
            panel.Place();
            return 0;
        });
        Thread.Sleep(500);
        string said = OnRhino.Now(() => panel.Message);
        OnRhino.StopCommand();
        Assert.That(said, Does.Contain("Finish the command"));
    }
}
