using System.Text.Json.Nodes;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The Wall and Door pages of the Properties panel.</summary>
public sealed class PanelTests : RhinoTest
{
    internal static void Change(ObjectKind kind, Guid[] ids, string key, string typed) => OnRhino.Do(() =>
    {
        if (key == "link_to_level")
        {
            // The link to levels is on the page Constraints, and not on the page of the object.
            ConstraintsPage constraints = new();
            constraints.Use(Doc, ids);
            constraints.LevelBox.Checked = typed == "Yes";
            return;
        }
        SettingsPage page = new(kind);
        page.Show(Doc, ids);
        SettingField field = SettingField.OfDrawn(kind).Single(f => f.Key == key);
        switch (page.Settings.Control(key))
        {
            case TextBox box:
                box.Text = typed;
                page.Settings.Commit(field, box);
                break;
            case CheckBox check:
                check.Checked = typed == "Yes";
                break;
            case DropDown list:
                list.SelectedIndex = Array.FindIndex(field.ChoicesIn(Doc), c => c.Label == typed);
                break;
        }
    });

    internal static string Shown(ObjectKind kind, Guid[] ids, string key) => OnRhino.Get(() =>
    {
        if (key == "link_to_level")
        {
            ConstraintsPage constraints = new();
            constraints.Use(Doc, ids);
            return constraints.LevelBox.Checked?.ToString() ?? "(Varies)";
        }
        SettingsPage page = new(kind);
        page.Show(Doc, ids);
        return page.Settings.Control(key) switch
        {
            TextBox box => box.Text.Length > 0 ? box.Text : $"({box.PlaceholderText})",
            CheckBox check => check.Checked?.ToString() ?? "(Varies)",
            Label note => note.Visible ? note.Text : "(hidden)",
            DropDown list => list.SelectedValue is ListItem item ? item.Text : "(Varies)",
            _ => "",
        };
    });

    [Test]
    public void SeveralWallsChangeTogetherInOneStep()
    {
        Guid[] walls = [Wall(0, 0, 4, 0), Wall(4, 0, 4, 3)];
        Assert.That(Shown(ObjectKind.Wall, walls, "height"), Does.StartWith("(Automatic (2.7"));
        OneAction(() => Change(ObjectKind.Wall, walls, "height", "3"));
        Assert.That(walls.Select(w => Box(w).Max.Z), Is.All.EqualTo(3).Within(1e-5));
        OneAction(() => Change(ObjectKind.Wall, [walls[0]], "height", "3500 mm"));
        Assert.That(Box(walls[0]).Max.Z, Is.EqualTo(3.5).Within(1e-5));
        Assert.That(Shown(ObjectKind.Wall, walls, "height"), Is.EqualTo("(Varies)"));
        OneAction(() => Change(ObjectKind.Wall, walls, "height", "Automatic"));
        Assert.That(walls.Select(w => Box(w).Max.Z), Is.All.EqualTo(2.7).Within(1e-5));
    }

    /// <summary>The box shows 2.7 for this height, and leaving it must not make the wall that high.</summary>
    [TestCase(1, 1)]
    [TestCase(1, 4)]
    [TestCase(4, 1)]
    public void ABoxThatIsOnlyLeftChangesNothing(int shown, int later)
    {
        const double height = 2.71234567;
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Height", CurvaLite.Core.Edits.Change(ObjectKind.Wall, [wall], "height", height)));
        OnRhino.Do(() =>
        {
            Doc.ModelDistanceDisplayPrecision = shown;
            SettingsPage page = new(ObjectKind.Wall);
            page.Show(Doc, [wall]);
            Doc.ModelDistanceDisplayPrecision = later;
            foreach (SettingField field in SettingField.OfDrawn(ObjectKind.Wall))
            {
                if (page.Settings.Control(field.Key) is TextBox box)
                {
                    page.Settings.Commit(field, box);
                }
            }
        });
        Assert.That(Setting(wall, "height")!.GetValue<double>(), Is.EqualTo(height));
    }

    [TestCase("name", "Outside wall", "Outside wall")]
    [TestCase("description", "Façade – “north”", "Façade – “north”")]
    [TestCase("tag", "W1", "W1")]
    [TestCase("style", "Partition 100 mm", "Partition 100 mm")]
    [TestCase("load_bearing", "No", "False")]
    [TestCase("elevation", "1", "1")]
    [TestCase("alignment", "Left", "Left")]
    [TestCase("alignment_offset", "0.1", "0.1")]
    [TestCase("cleanup_radius", "0.2", "0.2")]
    [TestCase("maximum_extension", "0.5", "0.5")]
    [TestCase("link_to_level", "No", "False")]
    public void EveryWallSettingCanBeChanged(string key, string typed, string shown)
    {
        Guid[] wall = [Wall(0, 0, 4, 0)];
        OneAction(() => Change(ObjectKind.Wall, wall, key, typed));
        Assert.That(Shown(ObjectKind.Wall, wall, key), Does.StartWith(shown));
    }

    [TestCase("name", "Front door", "Front door")]
    [TestCase("width", "0.9", "0.9")]
    [TestCase("height", "2.1", "2.1")]
    [TestCase("cut_depth", "0.2", "0.2")]
    [TestCase("alignment", "Exterior", "Exterior")]
    [TestCase("alignment_offset", "0.05", "0.05")]
    [TestCase("horizontal_alignment", "Left", "Left")]
    [TestCase("vertical_alignment", "Top", "Top")]
    [TestCase("elevation", "0.5", "0.5")]
    [TestCase("opens_to", "Right", "Right")]
    [TestCase("hinge", "End", "End")]
    [TestCase("maximum_aperture", "100", "100%")]
    [TestCase("aperture", "0%", "0%")]
    [TestCase("link_to_level", "No", "False")]
    public void EveryDoorSettingCanBeChanged(string key, string typed, string shown)
    {
        Wall(0, 0, 4, 0);
        Guid[] door = [Door(2, 0)];
        OneAction(() => Change(ObjectKind.Door, door, key, typed));
        Assert.That(Shown(ObjectKind.Door, door, key), Does.StartWith(shown));
    }

    [TestCase("name", "Hatch", "Hatch")]
    [TestCase("width", "1.2", "1.2")]
    [TestCase("height", "1", "1")]
    [TestCase("cut_depth", "0.2", "0.2")]
    [TestCase("alignment", "Interior", "Interior")]
    [TestCase("alignment_offset", "0.05", "0.05")]
    [TestCase("horizontal_alignment", "Right", "Right")]
    [TestCase("vertical_alignment", "Top", "Top")]
    [TestCase("elevation", "0.5", "0.5")]
    public void EveryOpeningSettingCanBeChanged(string key, string typed, string shown)
    {
        Wall(0, 0, 4, 0);
        Guid[] opening = [Opening(2, 0)];
        OneAction(() => Change(ObjectKind.Opening, opening, key, typed));
        Assert.That(Shown(ObjectKind.Opening, opening, key), Does.StartWith(shown));
    }

    [Test]
    public void AnOpeningHasNoSettingsOfADoorsLeaf() => OnRhino.Do(() =>
    {
        string[] keys = [.. SettingField.Of(ObjectKind.Opening).Select(f => f.Key)];
        Assert.That(keys, Does.Not.Contain("opens_to").And.Not.Contain("hinge").And.Not.Contain("aperture").And.Not.Contain("maximum_aperture"));
        // What is shown of its hole comes last.
        Assert.That(keys[^2..], Is.EqualTo(new[] { "area", "volume" }));
        Assert.That(keys, Does.Contain("width").And.Contain("cut_depth").And.Contain("elevation"));
    });

    [Test]
    public void TheAreaAndTheVolumeOfAHoleAreShownForDoorsWindowsAndOpenings()
    {
        Wall(0, 0, 4, 0);
        Guid[] opening = [Opening(2, 0)];
        Change(ObjectKind.Opening, opening, "width", "1");
        Change(ObjectKind.Opening, opening, "height", "2");
        Assert.That(Shown(ObjectKind.Opening, opening, "area"), Does.StartWith("2"));
        Assert.That(Shown(ObjectKind.Opening, opening, "volume"), Does.StartWith("0.6"));
        Change(ObjectKind.Opening, opening, "cut_depth", "0.1");
        Assert.That(Shown(ObjectKind.Opening, opening, "volume"), Does.StartWith("0.2"));
        Guid[] door = [Door(3, 0)];
        Assert.That(Shown(ObjectKind.Door, door, "area"), Does.Not.StartWith("("), "a door has its area too");
    }

    [Test]
    public void ADoorsSizeIsTheSizeOfItsOpening()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid door = Door(2, 0);
        Change(ObjectKind.Door, [door], "width", "1");
        AssertRight();
        AssertVolume(wall, FourMetreWall - (1 * 2 * 0.3));
    }

    [TestCase("banana")]
    [TestCase("-1")]
    [TestCase("0")]
    public void AValueThatCannotBeUsedChangesNothing(string typed)
    {
        Guid wall = Wall(0, 0, 4, 0);
        string before = State();
        Change(ObjectKind.Wall, [wall], "height", typed);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void TheSettingsPanelBeforeDrawingChangesWhatIsDrawn()
    {
        // The panel belongs to the command, so it is tried with the settings it edits.
        JsonObject settings = SettingField.Starting(ObjectKind.Wall);
        OnRhino.Do(() =>
        {
            using SettingsForm form = SettingsForm.Open(Doc, ObjectKind.Wall, settings, true)!;
            Assert.That(form.Visible, Is.True);
            TextBox box = (TextBox)form.Settings.Control("height");
            box.Text = "3";
            form.Settings.Commit(SettingField.Of(ObjectKind.Wall).Single(f => f.Key == "height"), box);
            form.Close();
        });
        Assert.That(settings["height"]!.GetValue<double>(), Is.EqualTo(3));
    }

    [Test]
    public void TheCommandOpensItsPanelAndClosesItAgain()
    {
        Type("_Wall 0,0 4,0 _Enter _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(1));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(w => w.Visible)), Is.Zero);
    }

    [Test]
    public void TheLengthAreaThicknessAndVolumeOfAWallAreShownAndCannotBeTyped()
    {
        Guid wall = Wall(0, 0, 4, 0);
        string Shown(string key) => PanelTests.Shown(ObjectKind.Wall, [wall], key);
        Assert.That((Shown("length"), Shown("area"), Shown("thickness")), Is.EqualTo(("4.000 m", "10.8 m²", "0.300 m")));
        Assert.That(Shown("volume"), Does.StartWith("3.24"));
        Door(2, 0);
        Assert.That(Shown("area"), Is.EqualTo("10.8 m²"), "the area is of the wall as if it had no opening");
        Assert.That(Shown("volume"), Does.Not.StartWith("3.24").And.StartWith("2."), "the volume loses what the door takes");
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Wall);
            page.Show(Doc, [wall]);
            Assert.That(new[] { "length", "area", "thickness", "volume" }.Select(k => page.Settings.Control(k)), Is.All.InstanceOf<Label>());
        });
    }
}
