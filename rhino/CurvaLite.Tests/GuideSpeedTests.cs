using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Moving one guide with 100 walls and 50 columns on it must keep up.</summary>
public sealed class GuideSpeedTests : GuidesTest
{
    private const int Count = 50, Times = 7;

    private static double Say(string what, double[] times)
    {
        Array.Sort(times);
        TestContext.Out.WriteLine($"{what}: median {times[times.Length / 2]:0.0} ms, fastest {times[0]:0.0} ms, slowest {times[^1]:0.0} ms, {times.Length} times");
        return times[times.Length / 2];
    }

    [Test]
    public void MovingAGuideWithAHundredWallsAndFiftyColumnsKeepsUp()
    {
        Guid guide = Guid.NewGuid();
        Guid[] along = [.. Enumerable.Range(0, Count).Select(_ => Guid.NewGuid())], ending = [.. along.Select(_ => Guid.NewGuid())];
        Guid[] columns = [.. along.Select(_ => Guid.NewGuid())];
        OnRhino.Do(() =>
        {
            JsonObject wall = SettingField.Starting(ObjectKind.Wall), column = SettingField.Starting(ObjectKind.Column);
            LevelList levels = LevelStore.Of(Doc).List;
            Models.For(Doc).EditAsAction("Make",
            [
                GuideEdits.Add(guide, [0, -1], [0, (6 * Count) + 1], levels, SettingField.Starting(ObjectKind.Guide)),
                .. along.Select((id, i) => Edits.AddWall(id, [0, 6 * i], [0, (6 * i) + 4], wall)),
                .. ending.Select((id, i) => Edits.AddWall(id, [0, (6 * i) + 5], [4, (6 * i) + 5], wall)),
                .. columns.Select((id, i) => Edits.AddMember(ObjectKind.Column, id, [0, (6 * i) + 5.6, 0], null, column)),
            ]);
        });
        Show("Top", new(-2, -2, 0, 6, (6 * Count) + 2, 3));
        double[] change = [.. Enumerable.Range(0, Times).Select(i => OnRhino.Get(() =>
        {
            Stopwatch watch = Stopwatch.StartNew();
            Models.For(Doc).EditAsAction("Move", GuideEdits.MoveWith([guide], MoveBy(i % 2 == 0 ? 1 : -1), []));
            Doc.Views.ActiveView.Redraw();
            return watch.Elapsed.TotalMilliseconds;
        }))];
        double changed = Say("Moving one guide with 100 walls and 50 columns: core, blocks, undo record and redraw", change);
        Assert.That(Middle(along[0]).X, Is.EqualTo(1).Within(1e-6));
        Assert.That(Middle(columns[^1]).X, Is.EqualTo(1).Within(1e-6));
        Assert.That(Box(ending[0]).Max.X, Is.EqualTo(4.15).Within(0.2), "stretched, not moved");
        AssertRight();
        double[] command = [.. Enumerable.Range(0, Times).Select(i =>
        {
            Select(guide);
            Stopwatch watch = Stopwatch.StartNew();
            Type(i % 2 == 0 ? "_Move 0,0 -1,0" : "_Move 0,0 1,0");
            OnRhino.WaitUntilIdle();
            return watch.Elapsed.TotalMilliseconds;
        })];
        double moved = Say("The same with Rhino's Move, until Rhino is idle again", command);
        Assert.That(Middle(along[0]).X, Is.EqualTo(0).Within(1e-6));
        AssertRight();
        Assert.That(new[] { changed, moved }, Is.All.LessThan(3000));
    }
}
