using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace CurvaLite.Tests;

/// <summary>
/// A corner that is given up because joining it takes too long is shown with plain ends. When the join ends after all,
/// the walls get their corner back by themselves. The core is told to give up at once, as on a very slow computer.
/// </summary>
public sealed class LateResultTests : RhinoTest
{
    [TearDown]
    public void GiveUpAsUsualAgain() => Hurry(false);

    private static void Hurry(bool on) => NativeCore.Call(new JsonObject { ["do"] = "hurry", ["on"] = on });

    /// <summary>Draw two walls from a corner at the origin while everything is given up. Called on Rhino's thread, so Rhino is not idle in between.</summary>
    private static Guid[] DrawGivenUp()
    {
        var wall = UI.SettingField.Starting(ObjectKind.Wall);
        Hurry(true);
        Models.For(Doc).EditAsAction("Corner",
            [Edits.AddWall(Guid.NewGuid(), [4, 0], [0, 0], wall), Edits.AddWall(Guid.NewGuid(), [0, 0], [0, 3], wall)]);
        Hurry(false);
        return [.. Doc.Objects.GetObjectList(ObjectType.InstanceReference)
            .Where(o => ObjectRecord.Read(o)?.Kind == ObjectKind.Wall).Select(o => o.Id)];
    }

    /// <summary>
    /// How far before the corner the two walls reach, each across the other. Joined, half a wall each; ending plainly,
    /// one of them not at all.
    /// </summary>
    private static double Reach(Guid[] walls) => walls.Max(id =>
    {
        var box = Doc.Objects.FindId(id).Geometry.GetBoundingBox(true);
        // The wall along x reaches past the corner in x, the other one in y. Across itself each is as wide as a wall.
        return box.Max.X > 1 ? box.Min.X : box.Min.Y;
    });

    [Test]
    public void AGivenUpCornerComesBackByItselfAndIsNoStepOfItsOwn()
    {
        (Guid[] walls, double plain) = OnRhino.Now(() =>
        {
            Guid[] made = DrawGivenUp();
            double reach = Reach(made);
            Doc.Objects.UnselectAll();
            Doc.Objects.Select(made[0], true, false);
            return (made, reach);
        });
        Assert.That(walls, Has.Length.EqualTo(2));
        Assert.That(plain, Is.EqualTo(0).Within(1e-5), "given up, the walls end plainly");
        // Nothing is done in Rhino while waiting. What is read now was there before this question woke it.
        Thread.Sleep(5000);
        Assert.That(OnRhino.Now(() => Reach(walls)), Is.EqualTo(-0.15).Within(1e-5), "the corner is back");
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(walls[0]).IsSelected(false)), Is.GreaterThan(0), "still selected");
        AssertRight();

        // Once back, nothing is written again.
        string shapes = State();
        OnRhino.Do(() => Doc.Modified = false);
        Thread.Sleep(2000);
        OnRhino.Do(() => Doc.Views.Redraw());
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "the file is not changed again");
        Assert.That(State(), Is.EqualTo(shapes));

        Type("_Undo");
        Assert.That(Ids(ObjectKind.Wall), Is.Empty, "one undo takes the walls away");
        AssertRight();
    }

    [Test]
    public void NothingChangesWhileACommandRuns()
    {
        Guid[] walls = [];
        RhinoApp.InvokeOnUiThread(() =>
        {
            walls = DrawGivenUp();
            // This asks for a point, and so does not end by itself.
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_Point", true);
        });
        Thread.Sleep(5000);
        (bool running, double reach) = OnRhino.Now(() => (Command.InCommand(), Reach(walls)));
        Assert.That(running, Is.True, "the command still asks");
        Assert.That(reach, Is.EqualTo(0).Within(1e-5), "the walls wait for the command to end");
        OnRhino.StopCommand();
        OnRhino.WaitUntilIdle();
        Thread.Sleep(1000);
        Assert.That(OnRhino.Get(() => Reach(walls)), Is.EqualTo(-0.15).Within(1e-5), "the corner is back");
        AssertRight();
    }

    [Test]
    public void WhatWasUndoneCanStillBeRedone()
    {
        Guid[] walls = OnRhino.Now(() =>
        {
            Guid[] made = DrawGivenUp();
            uint record = Doc.BeginUndoRecord("Point");
            Doc.Objects.AddPoint(new Rhino.Geometry.Point3d(9, 9, 0));
            Doc.EndUndoRecord(record);
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, "_Undo", false);
            return made;
        });
        Thread.Sleep(5000);
        Assert.That(OnRhino.Now(() => Reach(walls)), Is.EqualTo(0).Within(1e-5), "the corner waits while there is something to redo");
        Type("_Redo");
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Point).Count()), Is.EqualTo(1), "redone");
        Type("_SelNone");
        Assert.That(OnRhino.Get(() => Reach(walls)), Is.EqualTo(0).Within(1e-5), "and still after the redo");
        OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Point");
            Doc.Objects.AddPoint(new Rhino.Geometry.Point3d(8, 8, 0));
            Doc.EndUndoRecord(record);
        });
        Assert.That(OnRhino.Get(() => Reach(walls)), Is.EqualTo(-0.15).Within(1e-5), "back after the next change");
        AssertRight();
    }
}
