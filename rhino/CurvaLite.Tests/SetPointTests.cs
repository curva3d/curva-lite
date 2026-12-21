using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A new insertion, start or end point picked in the model, and typed in the panel (docs/behaviour/39).</summary>
public sealed class SetPointTests : MembersTest
{
    private static double[][] Ends(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.MemberEnds!);

    private static double[][] Path(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.PathPoints!);

    [Test]
    public void AColumnStandsOnAPickedPointInOneStep()
    {
        Guid column = Column(1, 1);
        OneAction(() => Type($"_-ColumnSetPoint _SelID {column} 5,6,0"));
        Assert.That(Ends(column)[0].Take(2), Is.EqualTo(new[] { 5.0, 6.0 }).Within(1e-6));
    }

    [Test]
    public void ABeamTakesAPickedStartOrEnd()
    {
        Guid beam = Beam("0,0,3", "4,0,3");
        OneAction(() => Type($"_-BeamSetPoint _SelID {beam} 1,2,3"));
        Assert.That(Ends(beam)[0].Take(2), Is.EqualTo(new[] { 1.0, 2.0 }).Within(1e-6));
        Assert.That(Ends(beam)[1][0], Is.EqualTo(4).Within(1e-6), "the other end stays");
        OneAction(() => Type($"_-BeamSetPoint _SelID {beam} _End 9,2,3"));
        Assert.That(Ends(beam)[1].Take(2), Is.EqualTo(new[] { 9.0, 2.0 }).Within(1e-6));
        Assert.That(Ends(beam)[0][0], Is.EqualTo(1).Within(1e-6));
    }

    [Test]
    public void ARailingTakesAPickedStartOrEnd()
    {
        Guid railing = Make("_-Railing 0,0 3,0 3,2 _Enter _Enter", ObjectKind.Railing);
        OneAction(() => Type($"_-RailingSetPoint _SelID {railing} -1,0,0"));
        Assert.That(Path(railing)[0].Take(2), Is.EqualTo(new[] { -1.0, 0.0 }).Within(1e-6));
        OneAction(() => Type($"_-RailingSetPoint _SelID {railing} _End 3,5,0"));
        Assert.That(Path(railing)[^1].Take(2), Is.EqualTo(new[] { 3.0, 5.0 }).Within(1e-6));
        Assert.That(Path(railing), Has.Length.EqualTo(3));
    }

    [Test]
    public void ACurtainWallTakesAPickedStartOrEnd()
    {
        Guid wall = Make("_-CurtainWall 0,0 6,0 _Enter", ObjectKind.CurtainWall);
        OneAction(() => Type($"_-CurtainWallSetPoint _SelID {wall} _End 8,0,0"));
        double[] end = OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.End);
        Assert.That(end[0], Is.EqualTo(8).Within(1e-6));
    }

    [Test]
    public void ThePanelOfAColumnShowsItsInsertionPointAndMovesItWhenTyped()
    {
        Guid column = Column(2, 3);
        Assert.That(PanelTests.Shown(ObjectKind.Column, [column], "insertion_point").Split(',').Take(2).Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)),
            Is.EqualTo(new[] { 2.0, 3.0 }).Within(1e-6));
        OneAction(() => PanelTests.Change(ObjectKind.Column, [column], "insertion_point", "7, 8, 0"));
        Assert.That(Ends(column)[0].Take(2), Is.EqualTo(new[] { 7.0, 8.0 }).Within(1e-6));
    }

    [Test]
    public void PointsOnShowsThePointsOfSeveralObjectsOfEveryKind()
    {
        Guid column = Column(1, 1);
        Guid beam = Beam("0,5,3", "4,5,3");
        Guid railing = Make("_-Railing 0,8 3,8 _Enter _Enter", ObjectKind.Railing);
        Guid wall = Make("_-CurtainWall 0,12 6,12 _Enter", ObjectKind.CurtainWall);
        Select(column, beam, railing, wall);
        Type("_PointsOn");
        Guid[] shown = OnRhino.Get(() => CurvaLite.Display.Handles.Shown(Doc).Select(h => h.Id).Distinct().ToArray());
        Assert.That(shown, Is.EquivalentTo(new[] { column, beam, railing, wall }));
        Type("_PointsOff");
    }

    [TestCase(ObjectKind.Column, 1)]
    [TestCase(ObjectKind.Beam, 2)]
    [TestCase(ObjectKind.Railing, 2)]
    [TestCase(ObjectKind.CurtainWall, 2)]
    [TestCase(ObjectKind.Door, 1)]
    [TestCase(ObjectKind.Window, 1)]
    [TestCase(ObjectKind.Opening, 1)]
    [TestCase(ObjectKind.Wall, 0)]
    public void TheLocationButtonOffersWhatTheKindCanDo(object kind, int count) =>
        Assert.That(LocationMenu.Commands((ObjectKind)kind), Has.Length.EqualTo(count));

    [TestCase("Door")]
    [TestCase("Opening")]
    public void ADoorOrAnOpeningSlidesToAPickedPlaceInItsWallInOneStep(string kind)
    {
        Wall(0, 0, 4, 0);
        Guid thing = kind == "Door" ? Door(1, 0) : Opening(1, 0);
        OneAction(() => Type($"_-{kind}SetPoint _SelID {thing} 3,0,0"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(thing)!.Frame.Origin[0]), Is.EqualTo(3).Within(1e-6));
        AssertRight();
    }
}
