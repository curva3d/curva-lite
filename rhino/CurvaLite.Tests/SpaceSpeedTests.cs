using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Filling rooms among 300 walls must keep up.</summary>
public sealed class SpaceSpeedTests : SpacesTest
{
    private const int Times = 7, Side = 12;

    private static double Measure(string what, Func<int, Action> once)
    {
        double[] times = [.. Enumerable.Range(0, Times).Select(i => OnRhino.Get(() =>
        {
            Action action = once(i);
            Stopwatch watch = Stopwatch.StartNew();
            action();
            return watch.Elapsed.TotalMilliseconds;
        })).Order()];
        TestContext.Out.WriteLine($"{what}: median {times[Times / 2]:0.0} ms, fastest {times[0]:0.0} ms, slowest {times[^1]:0.0} ms, {Times} times");
        return times[Times / 2];
    }

    [Test]
    public void FillingRoomsAmongThreeHundredWallsKeepsUp()
    {
        JsonObject wall = OnRhino.Get(() => SettingField.Starting(ObjectKind.Wall)), space = OnRhino.Get(() => SettingField.Starting(ObjectKind.Space));
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Walls",
        [
            .. from row in Enumerable.Range(0, Side + 1) from at in Enumerable.Range(0, Side)
               from isAlong in new[] { true, false }
               select isAlong ? Edits.AddWall(Guid.NewGuid(), [at * 4, row * 4], [(at + 1) * 4, row * 4], wall)
                   : Edits.AddWall(Guid.NewGuid(), [row * 4, at * 4], [row * 4, (at + 1) * 4], wall),
        ]));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(312));
        Show("Top", new(0, 0, 0, 48, 48, 3));
        JsonObject In(Guid id, int room) => SpaceEdits.Add(id, SpaceEdits.Room([(room * 4) + 2, 2]), 0, SpatialElements.Around(Doc), space);
        double fill = Measure("Filling one room among 312 walls, undo record and redraw included", i => () => Models.For(Doc).EditAsAction("Space", In(Guid.NewGuid(), i)));
        double preview = Measure("The preview of one room for one place of the cursor, view.Redraw included", i => () =>
        {
            using PreviewConduit conduit = new(Doc);
            conduit.Show(In(Guid.NewGuid(), i));
            Assert.That(conduit.Error, Is.Null);
            Doc.Views.ActiveView.Redraw();
        });
        Guid[] all = [.. Enumerable.Range(0, Side * Side).Select(_ => Guid.NewGuid())];
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Spaces", [.. all.Select((id, i) => SpaceEdits.Add(
            id, SpaceEdits.Room([(i % Side * 4) + 2, (i / Side * 4) + 2]), 0, SpatialElements.Around(Doc), space))]));
        double update = Measure($"Updating {all.Length} spaces, nothing changed, undo record and redraw included",
            _ => () => Models.For(Doc).EditAsAction("Update", SpaceEdits.Update(all, SpatialElements.Around(Doc))));
        AssertRight();
        Assert.That(new[] { fill, update }, Is.All.LessThan(1000));
        Assert.That(preview, Is.LessThan(100));
    }
}
