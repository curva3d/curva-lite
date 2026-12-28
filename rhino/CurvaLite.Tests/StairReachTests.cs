using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;

namespace CurvaLite.Tests;

/// <summary>A wall and a column under a stair: they reach its underside, follow a change to it, and let go. Each step is one undo.</summary>
public sealed class StairReachTests : MembersTest
{
    private static double TopOf(Guid wall) => OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.Top[2]);

    private static double ColumnTop(Guid column) => OnRhino.Get(() => Models.Find(Doc)!.Get(column)!.MemberEnds![1][2]);

    /// <summary>Fourteen treads along x, the same as the stair the core tests use.</summary>
    private Guid Flight() => Make("_-Stair _Tread=\"280 mm\" _NumberOfSteps=_Automatic 0,0 9,0 _Enter", ObjectKind.Stair);

    private static void SetStair(Guid stair, string key, System.Text.Json.Nodes.JsonNode value) =>
        Edit(Edits.Change(ObjectKind.Stair, [stair], key, value));

    private void Extend(string command, Guid reaching, Guid reached) =>
        Type($"_-{command} _SelID {reaching} _Enter _Enter _SelID {reached} _Enter");

    [Test]
    public void AWallUnderAFlightReachesItAndFollowsItAndLetsGo()
    {
        Guid stair = Flight();
        Guid wall = Wall(1, 0, 2, 0);
        Guid twin = Wall(1, 6, 2, 6);
        double before = Volume(wall);
        double fresh = Volume(twin);
        Assert.That(before, Is.EqualTo(fresh).Within(1e-6), $"before the reach: the wall {before} against a fresh wall {fresh}");
        OneAction(() => Extend("WallExtend", wall, stair));
        Assert.That(Volume(wall), Is.LessThan(before - 1e-6), $"the block on screen is cut: {Volume(wall)} against {before};");
        double reached = TopOf(wall);
        Assert.That(reached, Is.Not.EqualTo(2.7).Within(1e-6), History);
        SetStair(stair, "height", System.Text.Json.Nodes.JsonValue.Create(2.4)!);
        Assert.That(TopOf(wall), Is.Not.EqualTo(reached).Within(1e-6), "it follows the stair");
        OneAction(() => Type($"_-WallUnextend _SelID {wall} _Enter _All"));
        Assert.That(TopOf(wall), Is.EqualTo(2.7).Within(1e-6), History);
        Assert.That(Volume(wall), Is.EqualTo(before).Within(1e-6), $"after unextend: {Volume(wall)} against the start {before} and a fresh wall {fresh}");
    }

    [Test]
    public void AColumnUnderAFlightReachesItAndFollowsItAndLetsGo()
    {
        Guid stair = Flight();
        Guid column = Column(1.5, 0);
        Guid twin = Column(1.5, 6);
        double columnBefore = Volume(column);
        double topBefore = ColumnTop(column);
        double fresh = Volume(twin);
        Assert.That(columnBefore, Is.EqualTo(fresh).Within(1e-6), $"before the reach: the column {columnBefore} against a fresh column {fresh}");
        OneAction(() => Extend("ColumnExtend", column, stair));
        Assert.That(Volume(column), Is.LessThan(columnBefore - 1e-6), $"the block on screen is cut: {Volume(column)} against {columnBefore}");
        double reached = ColumnTop(column);
        Assert.That(reached, Is.Not.EqualTo(topBefore).Within(1e-6), History);
        SetStair(stair, "height", System.Text.Json.Nodes.JsonValue.Create(2.4)!);
        Assert.That(ColumnTop(column), Is.Not.EqualTo(reached).Within(1e-6), "it follows the stair");
        OneAction(() => Type($"_-ColumnUnextend _SelID {column} _Enter _All"));
        Assert.That(ColumnTop(column), Is.EqualTo(topBefore).Within(1e-6), History);
        Assert.That(Volume(column), Is.EqualTo(columnBefore).Within(1e-6), $"after unextend: {Volume(column)} against the start {columnBefore} and a fresh column {fresh}");
    }
}
