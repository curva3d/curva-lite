using CurvaLite.Display;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The level marks and the scale symbol: which views get them, the round lengths, and the switches on the options page.</summary>
public sealed class LevelMarksTests : RhinoTest
{
    [Test]
    public void TheScaleBarIsTheLongestRoundLengthThatFits()
    {
        Assert.That(ScaleLength.Round(10, 120), Is.EqualTo(10).Within(1e-12), "12 units wanted, 10 fits");
        Assert.That(ScaleLength.Round(1, 120), Is.EqualTo(100).Within(1e-12), "120 wanted, 100 fits");
        Assert.That(ScaleLength.Round(1000, 120), Is.EqualTo(0.1).Within(1e-12), "0.12 wanted");
        Assert.That(ScaleLength.Round(3, 120), Is.EqualTo(20).Within(1e-12), "40 wanted, 20 fits");
        Assert.That(ScaleLength.Round(0, 120), Is.EqualTo(0), "no scale without pixels");
    }

    [Test]
    public void OnlyViewsThatLookAlongTheHorizonGetMarks()
    {
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            view.SetProjection(DefinedViewportProjection.Front, "Front", true);
            Assert.That(LevelMarkRules.IsElevation(view), Is.True, "front");
            view.SetProjection(DefinedViewportProjection.Top, "Top", true);
            Assert.That(LevelMarkRules.IsElevation(view), Is.False, "top");
            view.SetProjection(DefinedViewportProjection.Perspective, "Perspective", true);
            Assert.That(LevelMarkRules.IsElevation(view), Is.False, "perspective");
        });
    }

    [Test]
    public void MarksFollowTheZoomAndPerspectiveHasNoScale()
    {
        OnRhino.Do(() =>
        {
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            view.SetProjection(DefinedViewportProjection.Front, "Front", true);
            double perUnit = view.WorldToClient(Point3d.Origin).DistanceTo(view.WorldToClient(Point3d.Origin + view.CameraX));
            double three = LevelMarkRules.ScreenY(view, 0) - LevelMarkRules.ScreenY(view, 3);
            Assert.That(three, Is.EqualTo(3 * perUnit).Within(1e-6), "a level 3 units up is 3 units of screen above");
            view.SetProjection(DefinedViewportProjection.Perspective, "Perspective", true);
            Assert.That(view.IsParallelProjection, Is.False, "perspective is not drawn with a scale");
        });
    }

    [Test]
    public void AnOffSwitchDrawsNothingAndAPrintDrawsNothing()
    {
        OnRhino.Do(() =>
        {
            RhinoViewport front = Doc.Views.ActiveView.ActiveViewport;
            front.SetProjection(DefinedViewportProjection.Front, "Front", true);
            Assert.That(LevelMarkRules.Draws(true, false, front), Is.True, "on, front");
            Assert.That(LevelMarkRules.Draws(false, false, front), Is.False, "off draws nothing");
            Assert.That(LevelMarkRules.Draws(true, true, front), Is.False, "a print has no marks");
            Assert.That(ScaleSymbol.Draws(true, false, front), Is.True, "on, parallel");
            Assert.That(ScaleSymbol.Draws(false, false, front), Is.False, "off draws nothing");
            Assert.That(ScaleSymbol.Draws(true, true, front), Is.False, "a print has no scale");
            front.SetProjection(DefinedViewportProjection.Perspective, "Perspective", true);
            Assert.That(ScaleSymbol.Draws(true, false, front), Is.False, "perspective has no scale");
            Assert.That(LevelMarkRules.Draws(true, false, front), Is.False, "perspective has no marks");
        });
    }

    [Test]
    public void ATextWiderThanTheBarStaysInsideTheView()
    {
        // A text at the right edge is moved in; one wider than the view stays at the middle.
        Assert.That(ScaleSymbol.TextCentre(990, 300, 1000), Is.EqualTo(846).Within(1e-9));
        Assert.That(ScaleSymbol.TextCentre(0, 300, 1000), Is.EqualTo(154).Within(1e-9));
        double centre = ScaleSymbol.TextCentre(960, 200, 1000);
        Assert.That(centre - 100, Is.GreaterThanOrEqualTo(4));
        Assert.That(centre + 100, Is.LessThanOrEqualTo(996));
    }

    [Test]
    public void TheSwitchesAreRememberedAndCanBeTurnedOff()
    {
        try
        {
            OnRhino.Do(() => ViewSwitches.LevelMarks = false);
            Assert.That(OnRhino.Get(() => ViewSwitches.LevelMarks), Is.False);
        }
        finally
        {
            OnRhino.Do(() => ViewSwitches.LevelMarks = true);
        }
        try
        {
            OnRhino.Do(() => ViewSwitches.ScaleSymbol = false);
            Assert.That(OnRhino.Get(() => ViewSwitches.ScaleSymbol), Is.False);
        }
        finally
        {
            OnRhino.Do(() => ViewSwitches.ScaleSymbol = true);
        }
    }
}
