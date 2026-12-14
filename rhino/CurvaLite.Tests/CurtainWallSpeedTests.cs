using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A curtain wall of 30 by 12 m has 80 panes and hundreds of members. Drawing, dragging and a plan of it must keep up.</summary>
public sealed class CurtainWallSpeedTests : CurtainWallsTest
{
    private const int Times = 7;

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

    /// <summary>
    /// Rhino crashed here after about ten changes, when .NET freed the attributes of the parts while Rhino worked. The more
    /// parts, the sooner.
    /// </summary>
    [Test]
    public void ManyChangesInARowDoNotCrashRhino()
    {
        JsonObject settings = OnRhino.Get(() => SettingField.Starting(ObjectKind.CurtainWall));
        settings["height"] = 12;
        Guid id = Guid.NewGuid();
        OnRhino.Do(() =>
        {
            Models.For(Doc).EditAsAction("Curtain wall", Edits.AddWall(id, [0, 0], [30, 0], settings, ObjectKind.CurtainWall));
            for (int i = 0; i < 40; i++)
            {
                Models.For(Doc).EditAsAction("Point", Edits.MoveWallEnd(id, "end", [30.1 + (i * 0.011), 0], ObjectKind.CurtainWall));
            }
        });
        AssertRight();
    }

    [Test]
    public void ThirtyByTwelveMetresKeepUp()
    {
        Show("Perspective", new(0, 0, 0, 30, 1, 12));
        JsonObject settings = OnRhino.Get(() => SettingField.Starting(ObjectKind.CurtainWall));
        settings["height"] = 12;
        Guid small = Guid.NewGuid(), large = Guid.NewGuid();
        JsonObject New(Guid id, double y, double length) =>
            Edits.AddWall(id, [0, y], [length, y], (JsonObject)settings.DeepClone(), ObjectKind.CurtainWall);
        Action Do(JsonObject edit) => () => Models.For(Doc).EditAsAction("Curtain wall", edit);
        double drawing = Measure("Drawing 30 x 12 m, undo record included", i => Do(New(i == 0 ? large : Guid.NewGuid(), i * 2, 30 + (i * 0.011))));
        AssertRight();
        Assert.That(Grid(large), Is.EqualTo((20, 4)));
        TestContext.Out.WriteLine($"It has {Panels(large).Length} panels and {Members(large).Length} members");
        double drag = Measure("Letting go of a dragged end of 30 x 12 m, undo record included",
            i => Do(Edits.MoveWallEnd(large, "end", [30.1 + (i * 0.011), 0], ObjectKind.CurtainWall)));
        double Preview(string what, Guid id, double length) => Measure(what, i => () =>
        {
            using PreviewConduit conduit = new(Doc);
            conduit.Show(Edits.MoveWallEnd(id, "end", [length + (i * 0.011), 0], ObjectKind.CurtainWall), id);
            Assert.That(conduit.Error, Is.Null);
            Doc.Views.ActiveView.Redraw();
        });
        double preview = Preview("The preview of 30 x 12 m for one place of the cursor, view.Redraw included", large, 29);
        double moving = Measure("Moving 30 x 12 m, undo record included", i => Do(Edits.Transform([large], new JsonObject { ["kind"] = "move", ["by"] = new JsonArray(0.1, 0, 0) })));
        AssertRight();
        Guid level = GroundFloor;
        double plan = Measure("A plan drawing of 30 x 12 m", _ => () =>
            Assert.That(CurvaLite.Drawings.DrawingMaker.Make(Doc, null, DrawingEdits.NewPlan(level, [-1, -0.5], [32, 0.5]))!.Parts, Is.Not.Empty));
        NewModel(Rhino.UnitSystem.Meters);
        settings["height"] = 3;
        OnRhino.Do(Do(New(small, 0, 6)));
        double part = Preview("The preview of 6 x 3 m for one place of the cursor, view.Redraw included", small, 6);
        Assert.That(new[] { preview, part }, Is.All.LessThan(100));
        Assert.That(new[] { drawing, drag, moving }, Is.All.LessThan(2500));
        Assert.That(plan, Is.LessThan(5000));
    }
}
