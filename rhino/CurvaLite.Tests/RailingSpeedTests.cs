using System.Diagnostics;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A railing of 30 m with balusters has 286 parts. Drawing, dragging and a plan of it must keep up.</summary>
public sealed class RailingSpeedTests : RailingsTest
{
    private const int Times = 11;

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
    public void ThirtyMetresOfBalustersKeepUp()
    {
        Guid id = Guid.NewGuid();
        Show("Perspective", new(0, 0, 0, 30, 1, 1));
        System.Text.Json.Nodes.JsonObject settings = OnRhino.Get(() => SettingField.Starting(ObjectKind.Railing));
        double drawing = Measure("Drawing a railing of 30 m, undo record included", i =>
        {
            System.Text.Json.Nodes.JsonObject edit = Edits.AddRailing(i == 0 ? id : Guid.NewGuid(), [[0, i, 0], [30 + (i * 0.011), i, 0]], settings);
            return () => Models.For(Doc).EditAsAction("Railing", edit);
        });
        AssertRight();
        Assert.That((Posts(id).Length, Infill(id).Length), Is.EqualTo((26, 259)));
        double drag = Measure("Letting go of a dragged point, undo record included", i =>
        {
            System.Text.Json.Nodes.JsonObject edit = Edits.MoveRailingPoint(id, 1, [30.1 + (i * 0.011), 0, 0]);
            return () => Models.For(Doc).EditAsAction("Point", edit);
        });
        AssertRight();
        double preview = Measure("The preview for one place of the cursor, view.Redraw included", i => () =>
        {
            using PreviewConduit conduit = new(Doc);
            conduit.Show(Edits.MoveRailingPoint(id, 1, [29 + (i * 0.011), 0, 0]), id);
            Doc.Views.ActiveView.Redraw();
        });
        Guid level = GroundFloor;
        double Plan(string what) => Measure(what, _ => () =>
        {
            CurvaLite.Drawings.MadeDrawing made = CurvaLite.Drawings.DrawingMaker.Make(Doc, null, DrawingEdits.NewPlan(level, [-1, -0.5], [31, 0.5]))!;
            Assert.That(made.Parts, Is.Not.Empty);
        });
        double under = Plan("A plan drawing of it under the cut");
        PanelTests.Change(ObjectKind.Railing, [id], "elevation", "1");
        double through = Plan("A plan drawing of it with the cut through it");
        Assert.That(new[] { drawing, drag, preview }, Is.All.LessThan(100));
        Assert.That(new[] { under, through }, Is.All.LessThan(5000));
    }
}
