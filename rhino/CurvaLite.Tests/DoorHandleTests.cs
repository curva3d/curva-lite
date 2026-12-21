using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>The handle, the plate and the stop of a door style, set in the window of the door styles and kept in the file.</summary>
public sealed class DoorHandleTests : MembersTest
{
    private static DoorStyle First() => (DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door)[0];

    private static void Check(string when)
    {
        DoorStyle s = First();
        Assert.That(s.Handle, Is.True, when);
        Assert.That(s.HandleHeight, Is.EqualTo(0.12).Within(1e-9), when);
        Assert.That(s.HandleFrom, Is.EqualTo("top"), when);
        Assert.That(s.HandleEdge, Is.EqualTo(0.06).Within(1e-9), when);
        Assert.That(s.HandleSide, Is.EqualTo("exterior"), when);
        Assert.That(s.HandleKind, Is.EqualTo("knob"), when);
        Assert.That(s.HandlePlate, Is.EqualTo("round"), when);
        Assert.That(s.StopDepth, Is.EqualTo(0.045).Within(1e-9), when);
    }

    [Test]
    public void EveryFieldOfTheHandleOfADoorStyleIsSetInItsWindowAndFoundAgainAfterSavingAndOpening()
    {
        Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        InWindow(ObjectKind.Door, d => new DoorsDialog(Doc, d), (w, draft) =>
        {
            w.Select("Hinged");
            w.Type("handle", "Yes");
            w.Type("handle_from", "top");
            w.Type("handle_height", "0.12");
            w.Type("handle_edge", "0.06");
            w.Type("handle_side", "exterior");
            w.Type("handle_kind", "knob");
            w.Type("handle_plate", "rectangle");
            w.Type("handle_plate_direction", "level");
            w.Type("handle_plate", "round");
            w.Type("frame_follows", "Yes");
            w.Type("stop_depth", "0.045");
            Assert.That(draft.Error, Is.Null);
        });
        Check("in the window");
        Assert.That(OnRhino.Get(() => First().HandlePlateDirection), Is.EqualTo("level"));
        string[] parts = OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(door)).InstanceDefinition.GetObjects()
            .Select(o => o.Attributes.Name).Distinct().ToArray());
        Assert.That(parts, Does.Contain("Hardware"));
        string file = Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "handle.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        Check("after saving and opening");
        Assert.That(OnRhino.Get(() => First().HandlePlateDirection), Is.EqualTo("level"));
        AssertRight();
        // The next test starts from a model of its own, not from the file that was opened here.
        NewModel(UnitSystem.Meters);
    }
}
