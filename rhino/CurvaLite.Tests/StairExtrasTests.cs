using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;

namespace CurvaLite.Tests;

/// <summary>The first step number, the limits of the comfort rule and the clearance contour, as docs/behaviour/12 and 34 say.</summary>
public sealed class StairExtrasTests : StairsTest
{
    /// <summary>Near the horizon of a perspective view the cursor is so far away that the core would refuse the stair.</summary>
    [Test]
    public void ACursorNearTheHorizonDoesNotEndAStair()
    {
        Assert.That(Commands.StairCommand.Usable([12, -3]), Is.EqualTo(new double[] { 12, -3 }));
        Assert.That(Commands.StairCommand.Usable([4e9, 0]), Is.Null);
        Assert.That(Commands.StairCommand.Usable([0, double.NaN]), Is.Null);
    }

    [Test]
    public void TheFirstStepNumberStartsAtOneAndIsTypedInThePanelAlsoAsZeroOrNegative()
    {
        Guid stair = TwoFlights();
        Assert.That(PanelTests.Shown(ObjectKind.Stair, [stair], "first_step"), Is.EqualTo("1"));
        foreach (string typed in new[] { "0", "-4", "7" })
        {
            OneAction(() => PanelTests.Change(ObjectKind.Stair, [stair], "first_step", typed));
            Assert.That(PanelTests.Shown(ObjectKind.Stair, [stair], "first_step"), Is.EqualTo(typed));
        }
        string before = PanelTests.Shown(ObjectKind.Stair, [stair], "first_step");
        PanelTests.Change(ObjectKind.Stair, [stair], "first_step", "1.5");
        Assert.That(PanelTests.Shown(ObjectKind.Stair, [stair], "first_step"), Is.EqualTo(before), "not a whole number");
    }

    [Test]
    public void TheLimitsOfTheComfortRuleAreTypedInTheStyle()
    {
        Guid stair = TwoFlights();
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("comfort_rule", "Yes");
            w.Type("comfort_lowest", "600 mm");
            w.Type("comfort_highest", "650 mm");
            Assert.That(draft.Error, Is.Null);
            Assert.That(w.Chosen!.ComfortLowest, Is.EqualTo(0.6).Within(1e-9));
            w.Type("comfort_lowest", "700 mm");
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "the lowest has to be smaller than the highest");
            Assert.That(w.Chosen!.ComfortLowest, Is.EqualTo(0.6).Within(1e-9), "the old number comes back");
        }));
        Assert.That(Facts(stair).Note, Is.Null.Or.Contain("600 to 650 mm"));
    }

    [Test]
    public void AStairThatBreaksTheRuleIsMadeInAScriptAndTheCommandLineSaysSo()
    {
        Guid stair = Make("_-Stair _Tread=\"280 mm\" _NumberOfSteps=12 0,0 9,0 _Enter", ObjectKind.Stair);
        Assert.That(History, Does.Contain("Two risers and one tread are"));
        Assert.That(Facts(stair).Steps, Is.EqualTo(12));
    }

    [Test]
    public void TheClearanceContourIsAClosedCurveAtTheTopOfTheStair()
    {
        Guid stair = TwoFlights();
        int before = OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Curve).Count());
        OneAction(() => Type($"_-StairClearanceContour _SelID {stair} 2.0 0.2"));
        Rhino.Geometry.Curve[] curves = OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Curve).Select(o => o.Geometry).OfType<Rhino.Geometry.Curve>().ToArray());
        Assert.That(curves, Has.Length.EqualTo(before + 1));
        Rhino.Geometry.Curve contour = curves[^1];
        Assert.That(contour.IsClosed, Is.True);
        Assert.That(contour.GetBoundingBox(true).Min.Z, Is.EqualTo(3).Within(1e-6));
        Assert.That(contour.GetBoundingBox(true).Max.Z, Is.EqualTo(3).Within(1e-6));
    }

}
