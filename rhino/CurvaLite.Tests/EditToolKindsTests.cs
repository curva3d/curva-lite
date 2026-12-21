using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Flip, split and fillet for beams, railings and curtain walls as well as walls (docs/behaviour/22).</summary>
public sealed class EditToolKindsTests : MembersTest
{
    private static double[][] Ends(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.MemberEnds!);

    [Test]
    public void FlippingABeamSwapsItsEnds()
    {
        Guid beam = Beam("0,0,3", "4,0,3");
        OneAction(() => Type($"_-FlipDirection _SelID {beam} _Enter"));
        Assert.That(Ends(beam)[0][0], Is.EqualTo(4).Within(1e-6));
        Assert.That(Ends(beam)[1][0], Is.EqualTo(0).Within(1e-6));
    }

    [Test]
    public void FlippingARailingTurnsItsPathRoundAndACurtainWallItsEnds()
    {
        Guid railing = Make("_-Railing 0,0 3,0 3,2 _Enter _Enter", ObjectKind.Railing);
        OneAction(() => Type($"_-FlipDirection _SelID {railing} _Enter"));
        double[][] path = OnRhino.Get(() => Models.Find(Doc)!.Get(railing)!.PathPoints!);
        Assert.That(path[0].Take(2), Is.EqualTo(new[] { 3.0, 2.0 }).Within(1e-6));
        Guid wall = Make("_-CurtainWall 0,5 6,5 _Enter", ObjectKind.CurtainWall);
        OneAction(() => Type($"_-FlipDirection _SelID {wall} _Enter"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.Start[0]), Is.EqualTo(6).Within(1e-6));
    }

    [Test]
    public void ABeamIsSplitAtAPointAndTwoBeamsMeetInAFillet()
    {
        Guid beam = Beam("0,0,3", "6,0,3");
        OneAction(() => Type($"_-SplitObjects _SelID {beam} _Enter _Point 2,0,3 _Enter"));
        Assert.That(Ids(ObjectKind.Beam), Has.Length.EqualTo(2));
        Guid first = Beam("0,10,3", "4,10,3");
        Guid second = Beam("6,7,3", "6,13,3");
        OneAction(() => Type($"_-FilletObjects _Radius 0 _SelID {first} _SelID {second} _Enter"));
        Assert.That(Ends(first)[1][0], Is.EqualTo(6).Within(1e-6));
    }

    [Test]
    public void ARailingAndACurtainWallAreSplitAtAPoint()
    {
        Guid railing = Make("_-Railing 0,0 6,0 _Enter _Enter", ObjectKind.Railing);
        OneAction(() => Type($"_-SplitObjects _SelID {railing} _Enter _Point 2,0,0 _Enter"));
        Assert.That(Ids(ObjectKind.Railing), Has.Length.EqualTo(2));
        Guid wall = Make("_-CurtainWall 0,5 6,5 _Enter", ObjectKind.CurtainWall);
        OneAction(() => Type($"_-SplitObjects _SelID {wall} _Enter _Point 2,5,0 _Enter"));
        Assert.That(Ids(ObjectKind.CurtainWall), Has.Length.EqualTo(2));
    }

    [Test]
    public void TwoRailingsAndTwoCurtainWallsMeetInAFilletOfNoRadius()
    {
        Guid first = Make("_-Railing 0,0 4,0 _Enter _Enter", ObjectKind.Railing);
        Guid second = Make("_-Railing 6,-3 6,3 _Enter _Enter", ObjectKind.Railing);
        OneAction(() => Type($"_-FilletObjects _Radius 0 _SelID {first} _SelID {second} _Enter"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(first)!.PathPoints!)[^1][0], Is.EqualTo(6).Within(1e-6));
        Guid a = Make("_-CurtainWall 0,10 4,10 _Enter", ObjectKind.CurtainWall);
        Guid b = Make("_-CurtainWall 6,7 6,13 _Enter", ObjectKind.CurtainWall);
        OneAction(() => Type($"_-FilletObjects _Radius 0 _SelID {a} _SelID {b} _Enter"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(a)!.WallHandles!.End[0]), Is.EqualTo(6).Within(1e-6));
    }

    [Test]
    public void AFilletWithARadiusIsRefusedWithTheReasonAndChangesNothing()
    {
        Guid first = Beam("0,0,3", "4,0,3");
        Guid second = Beam("6,-3,3", "6,3,3");
        string before = State();
        Type($"_-FilletObjects _Radius 1 _SelID {first} _SelID {second} _Enter");
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("needs curved paths"));
    }
}
