using System.IO;
using Rhino;
using System.Collections.Generic;
using CurvaLite.Core;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.Tests;

/// <summary>The entrance door and the sash angle, chosen through the style window: kept when the window closes and reopens, and made in the model.</summary>
public sealed class EntranceAndSashTests : WindowsTest
{
    [Test]
    public void AnEntranceChosenInTheDoorStyleIsKeptAndMadeOnTheFloor()
    {
        Wall(0, 0, 4, 0);
        var notes = new List<string>();
        DoorsDialog.Notify = notes.Add;
        try
        {
            InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
            {
                w.Select("Hinged");
                w.Type("opening", "entrance");
                Assert.That(draft.Error, Is.Null);
            });
        }
        finally
        {
            DoorsDialog.Notify = text => MessageBox.Show(text, MessageBoxType.Information);
        }
        Assert.That(notes, Has.Count.EqualTo(1), "the sizes that were narrower moved up, with a message");
        // Reopened: the choice is still there.
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door).Single(s => s.Name == "Hinged")).Opening, Is.EqualTo("entrance"));
        Guid door = Make($"_-Door _Width=1.6 _Height=2.2 {Text(2)},0 {Text(2)},1 _Enter", ObjectKind.Door);
        Assert.That(PartsOf(door, "Leaf"), Is.Not.Empty, "an entrance has its leaf");
        Assert.That(PartsOf(door, "Frame"), Is.Not.Empty, "an entrance has its frame");
        AssertRight();
    }

    [Test]
    public void ASashAngleChosenInTheWindowStyleIsKeptAndTurnsTheSash()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Window, d => new WindowsDialog(Doc, d), (w, draft) =>
        {
            w.Select(OneLeaf);
            w.Type("sash_angle", "30");
            Assert.That(draft.Error, Is.Null);
        });
        // Reopened: the angle is still there.
        InWindow(ObjectKind.Window, d => new WindowsDialog(Doc, d), (w, draft) =>
        {
            w.Select(OneLeaf);
            Assert.That(draft.Error, Is.Null);
        });
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window).Single(s => s.Name == OneLeaf)).SashAngle, Is.EqualTo(30.0));
        Guid turned = Window(2, 0);
        InWindow(ObjectKind.Window, d => new WindowsDialog(Doc, d), (w, _) =>
        {
            w.Select(OneLeaf);
            w.Type("sash_angle", "0");
        });
        Guid closed = Window(4, 0);
        // The sash of the turned window stands somewhere else than the closed one.
        var a = PartsOf(turned, "Sash");
        var b = PartsOf(closed, "Sash");
        Assert.That(a, Is.Not.Empty, "the turned window has its sash");
        Assert.That(a.Select(p => p.Min).ToArray(), Is.Not.EqualTo(b.Select(p => p.Min).ToArray()), "a sash turned by its angle stands elsewhere than a closed one");
        AssertRight();
    }
    [Test]
    public void AnEntranceStandsOnTheFloor()
    {
        Wall(0, 0, 4, 0);
        DoorsDialog.Notify = _ => { };
        try
        {
            InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
            {
                w.Select("Hinged");
                w.Type("opening", "entrance");
            });
        }
        finally
        {
            DoorsDialog.Notify = text => MessageBox.Show(text, MessageBoxType.Information);
        }
        Guid door = Make($"_-Door _Width=1.6 _Height=2.2 {Text(2)},0 {Text(2)},1 _Enter", ObjectKind.Door);
        Assert.That(PartsOf(door, "Frame").Min(b => b.Min.Z), Is.EqualTo(0).Within(0.01), "the frame stands on the floor");
        Assert.That(PartsOf(door, "Leaf").Min(b => b.Min.Z), Is.EqualTo(0).Within(0.01), "the leaf stands on the floor");
    }

    [Test]
    public void ASashAngleIsKeptAfterSavingAndReopening()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Window, d => new WindowsDialog(Doc, d), (w, _) =>
        {
            w.Select(OneLeaf);
            w.Type("sash_angle", "30");
        });
        Guid turned = Window(2, 0);
        double[] before = PartsOf(turned, "Sash").Select(b => b.Min.X).ToArray();
        Reopen();
        Assert.That(((WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window).Single(s => s.Name == OneLeaf)).SashAngle, Is.EqualTo(30.0));
        Assert.That(PartsOf(turned, "Sash").Select(b => b.Min.X).ToArray(), Is.EqualTo(before).Within(0.001), "the sash turns as before");
    }

    private void Reopen()
    {
        string file = Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "entrance-sash.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
    }
    [Test]
    public void TheSashRowIsShownOnlyForSwingWindows()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Window, d => new WindowsDialog(Doc, d), (w, _) =>
        {
            w.Select(OneLeaf);
            w.PartList!.Choose("Sash");
            Assert.That(w.IsShown("sash_angle"), Is.True, "a swing window has the sash angle row");
            w.Type("opening", "sliding");
            Assert.That(w.IsShown("sash_angle"), Is.False, "a sliding window has no sash angle row");
            w.Type("opening", "swing");
            Assert.That(w.IsShown("sash_angle"), Is.True, "back to swing, the row comes back");
        });
    }

    [TestCase("Partition 100 mm", 0.1)]
    [TestCase("Outside wall 350 mm", 0.35)]
    public void AnEntranceCutsItsHoleThroughAThinAndAThickWall(string style, double thickness)
    {
        Guid wall = Make($"_-Wall _Style {style.Replace(' ', '_')} {Text(0)},0 {Text(4)},0 _Enter _Enter", ObjectKind.Wall);
        double before = Volume(wall);
        DoorsDialog.Notify = _ => { };
        try
        {
            InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, _) =>
            {
                w.Select("Hinged");
                w.Type("opening", "entrance");
            });
        }
        finally
        {
            DoorsDialog.Notify = text => MessageBox.Show(text, MessageBoxType.Information);
        }
        Guid door = Make($"_-Door _Width=1.6 _Height=2.2 {Text(2)},0 {Text(2)},1 _Enter", ObjectKind.Door);
        double cut = before - Volume(wall);
        double opening = 1.6 * 2.2 * thickness;
        Assert.That(cut, Is.GreaterThan(0.5 * opening), "the wall is cut through the entrance's opening");
        Assert.That(cut, Is.LessThan(opening * 1.01), "the wall is not cut beyond the opening");
        Assert.That(PartsOf(door, "Frame"), Is.Not.Empty, "the entrance has its frame in the hole");
        AssertRight();
    }
}
