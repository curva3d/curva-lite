using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Moving 100 doors with their tags must keep up.</summary>
public sealed class TagSpeedTests : TagsTest
{
    private const int Count = 100, Times = 7;

    private static double Say(string what, double[] times)
    {
        Array.Sort(times);
        TestContext.Out.WriteLine($"{what}: median {times[times.Length / 2]:0.0} ms, fastest {times[0]:0.0} ms, slowest {times[^1]:0.0} ms, {times.Length} times");
        return times[times.Length / 2];
    }

    private static JsonObject MoveBy(double x) => new() { ["kind"] = "move", ["by"] = Edits.Numbers(x, 0, 0) };

    [Test]
    public void MovingAHundredTaggedDoorsKeepsUp()
    {
        Guid[] walls = [.. Enumerable.Range(0, Count).Select(_ => Guid.NewGuid())], doors = [.. walls.Select(_ => Guid.NewGuid())];
        Guid[] tags = [.. walls.Select(_ => Guid.NewGuid())];
        OnRhino.Do(() =>
        {
            JsonObject wall = SettingField.Starting(ObjectKind.Wall);
            Models.For(Doc).EditAsAction("Walls", [.. walls.Select((id, i) => Edits.AddWall(id, [0, i * 3], [10, i * 3], wall))]);
        });
        OnRhino.Do(() =>
        {
            JsonObject door = SettingField.Starting(ObjectKind.Door);
            LevelList levels = LevelStore.Of(Doc).List;
            Models.For(Doc).EditAsAction("Doors",
            [
                .. doors.Select((id, i) =>
                {
                    JsonObject own = door.DeepClone().AsObject();
                    own["tag"] = $"D{i + 1}";
                    return Edits.AddDoor(ObjectKind.Door, id, [3, i * 3, 0], null, null, own);
                }),
                .. tags.Select((id, i) => TagEdits.Add(id, doors[i], null, levels, SettingField.Starting(ObjectKind.Tag))),
            ]);
        });
        Assert.That(Ids(ObjectKind.Tag), Has.Length.EqualTo(Count));
        Show("Top", new(0, 0, 0, 10, 300, 3));
        Point3d start = At(tags[0]);
        double[] change = [.. Enumerable.Range(0, Times).Select(i => OnRhino.Get(() =>
        {
            Stopwatch watch = Stopwatch.StartNew();
            Models.For(Doc).EditAsAction("Move", Edits.Transform(doors, MoveBy(i % 2 == 0 ? 1 : -1)));
            Doc.Views.ActiveView.Redraw();
            return watch.Elapsed.TotalMilliseconds;
        }))];
        double changed = Say("Moving 100 tagged doors: core, blocks, undo record and redraw", change);
        Assert.That(At(tags[0]).DistanceTo(start + Vector3d.XAxis), Is.LessThan(1e-6));
        AssertRight();
        double[] preview = [.. Enumerable.Range(0, Times).Select(i => OnRhino.Get(() =>
        {
            using PreviewConduit conduit = new(Doc);
            Stopwatch watch = Stopwatch.StartNew();
            conduit.Show(Edits.Transform(doors, MoveBy(0.1 * (i + 1))));
            Doc.Views.ActiveView.Redraw();
            return watch.Elapsed.TotalMilliseconds;
        }))];
        Say("The preview of that for one place of the cursor, redraw included", preview);
        double[] command = [.. Enumerable.Range(0, Times).Select(i =>
        {
            Select(doors);
            Stopwatch watch = Stopwatch.StartNew();
            Type(i % 2 == 0 ? "_Move 0,0 1,0" : "_Move 1,0 0,0");
            OnRhino.WaitUntilIdle();
            return watch.Elapsed.TotalMilliseconds;
        })];
        double moved = Say("Moving 100 tagged doors with Rhino's Move, until Rhino is idle again", command);
        AssertRight();
        Assert.That(new[] { changed, moved }, Is.All.LessThan(3000));
    }
}
