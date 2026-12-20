using System.Text.Json.Nodes;

using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Command = Rhino.Commands.Command;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>The insert window, as docs/behaviour/25-toolbar-and-menu.md says.</summary>
public sealed class InsertWindowTests : SlabsTest
{
    // An opening elevation is made with its own window and has no starting settings.
    private static readonly ObjectKind[] Kinds = [.. Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.OpeningElevation or ObjectKind.OwnProfile))];

    private static JsonObject Starting(ObjectKind kind) => kind == ObjectKind.Table
        ? new JsonObject { ["style"] = StyleStore.AllOf(Doc, kind)[0].Name, ["dynamic"] = true, ["name"] = "", ["description"] = "", ["scale"] = 100.0 } : SettingField.Starting(kind);

    [TearDown]
    public void OpenEveryGroup() => OnRhino.Now(() =>
    {
        foreach (string group in Enum.GetNames<SettingGroup>().Append("Preview"))
        {
            SettingGroups.Fold(group, false);
        }
        return 0;
    });

    [Test]
    public void TheSettingsAreInFourGroupsInTheSameOrder()
    {
        string[] slab = OnRhino.Get(() => new SettingsControl(SettingField.Of(ObjectKind.Slab)).Groups.Select(g => g.Name).ToArray());
        Assert.That(slab, Is.EqualTo(new[] { "General", "Display", "Geometry", "Location" }));
        string[] door = OnRhino.Get(() => new SettingsControl(SettingField.Of(ObjectKind.Door)).Groups.Select(g => g.Name).ToArray());
        Assert.That(door, Is.EqualTo(new[] { "General", "Display", "Geometry", "Location" }));
        // Nothing is lost between the groups.
        OnRhino.Do(() =>
        {
            foreach (ObjectKind kind in Kinds)
            {
                SettingsControl control = new(SettingField.Of(kind));
                Assert.That(SettingField.Of(kind).Select(f => control.Control(f.Key)), Is.Unique.And.No.Null, kind.Words());
            }
        });
    }

    [Test]
    public void WhatIsMeasuredIsNotAskedForANewObject() => OnRhino.Do(() =>
    {
        InsertView view = new(Doc, ObjectKind.Slab, Starting(ObjectKind.Slab));
        Assert.That(view.Settings.Groups.Single(g => g.Name == "Geometry").Content, Is.Not.Null);
        Assert.Throws<InvalidOperationException>((Action)(() => view.Settings.Control("volume")));
        Assert.That(view.Settings.Control("thickness"), Is.Not.Null);
    });

    [Test]
    public void AFoldedGroupStaysFoldedInTheNextWindow() => OnRhino.Do(() =>
    {
        SettingsControl first = new(SettingField.Of(ObjectKind.Slab));
        first.Groups.Single(g => g.Name == "Location").Expanded = false;
        SettingsControl next = new(SettingField.Of(ObjectKind.Wall));
        Assert.That(next.Groups.Where(g => !g.Expanded).Select(g => g.Name), Is.EqualTo(new[] { "Location" }));
    });

    [Test]
    public void EveryKindHasAPictureThatLeavesTheModelAlone()
    {
        Wall(0, 0, 4, 0);
        string before = State();
        OnRhino.Do(() =>
        {
            // An opening elevation is made of a door that is there, without this window. Furniture, elements and annotations ask for
            // a block first when the file has no style for them.
            ObjectKind[] others = [ObjectKind.OpeningElevation, ObjectKind.Furniture, ObjectKind.Element, ObjectKind.Annotation];
            foreach (ObjectKind kind in Kinds.Except(others))
            {
                InsertView view = new(Doc, kind, Starting(kind));
                Assert.That(view.Picture.Message, Is.Empty, kind.Words());
                Assert.That(view.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(0), kind.Words());
            }
        });
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ThePictureFollowsTheSettingsAndTheStyle() => OnRhino.Do(() =>
    {
        JsonObject settings = Starting(ObjectKind.Wall);
        InsertView view = new(Doc, ObjectKind.Wall, settings);
        double Height() => view.Picture.Drawn.SelectMany(d => d.Lines).Max(l => l.To.Z) - view.Picture.Drawn.SelectMany(d => d.Lines).Min(l => l.To.Z);
        double before = Height();
        settings["height"] = before + 1;
        view.Refresh();
        Assert.That(Height(), Is.EqualTo(before + 1).Within(1e-6));
        int lines = view.Picture.Drawn.Sum(d => d.Lines.Length);
        settings["style"] = "Outside wall 350 mm";
        view.Refresh();
        Assert.That(view.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(lines), "the layers");
    });

    [Test]
    public void ThePictureIsTheSameWhateverIsInTheModel()
    {
        static string Picture() => OnRhino.Get(() => string.Join("\n", new InsertView(Doc, ObjectKind.Wall, Starting(ObjectKind.Wall)).Picture.Drawn
            .SelectMany(d => d.Lines).Select(l => $"{l}")));
        string empty = Picture();
        Wall(0, 0, 0, 4);
        Wall(3, -2, 3, 2);
        Assert.That(Picture(), Is.EqualTo(empty), "walls that a new one would join");
    }

    [Test]
    public void AnErrorThatNobodyExpectedIsSaidAndDoesNotEndRhino() => OnRhino.Do(() =>
    {
        JsonObject settings = Starting(ObjectKind.Wall);
        InsertView view = new(Doc, ObjectKind.Wall, settings);
        RhinoApp.ClearCommandHistoryWindow();
        settings["tag"] = 5;
        TextBox box = (TextBox)view.Settings.Control("height");
        box.Text = "3";
        view.Settings.Commit(SettingField.Of(ObjectKind.Wall).Single(f => f.Key == "height"), box);
        Assert.That(RhinoApp.CommandHistoryWindowText, Does.Contain("Curva Lite"));
    });

    [Test]
    public void OnlyTheLastWindowThatOpenedIsTheCurrentOne() => OnRhino.Do(() =>
    {
        InsertWindow first = InsertWindow.Open(Doc, ObjectKind.Wall, Starting(ObjectKind.Wall), true)!;
        InsertWindow second = InsertWindow.Open(Doc, ObjectKind.Slab, Starting(ObjectKind.Slab), true)!;
        Assert.That(InsertWindow.Current, Is.SameAs(second));
        first.Dispose();
        Assert.That(InsertWindow.Current, Is.SameAs(second), "another one is gone");
        second.Dispose();
        Assert.That(InsertWindow.Current, Is.Null);
    });

    [Test]
    public void ThePanelThatTheSettingsLeaveIsEmptied() => OnRhino.Do(() =>
    {
        using InsertPanel one = new(), other = new();
        using InsertWindow window = InsertWindow.Open(Doc, ObjectKind.Wall, Starting(ObjectKind.Wall), true)!;
        window.MoveTo(one);
        Assert.That(one.Inside, Is.SameAs(window.View));
        window.MoveTo(other);
        Assert.That(other.Inside, Is.SameAs(window.View));
        Assert.That(one.Inside, Is.Not.SameAs(window.View).And.Not.Null);
    });

    [Test]
    public void AFoldedPictureIsNotWorkedOut() => OnRhino.Do(() =>
    {
        JsonObject settings = Starting(ObjectKind.Slab);
        InsertView view = new(Doc, ObjectKind.Slab, settings);
        Assert.That(view.Picture.Times, Is.EqualTo(1));
        view.Preview.Expanded = false;
        settings["elevation"] = 1.0;
        view.Refresh();
        Assert.That(view.Picture.Times, Is.EqualTo(1));
        view.Preview.Expanded = true;
        Assert.That(view.Picture.Times, Is.EqualTo(2));
    });

    [Test]
    public void SettingsThatCannotBeSayWhy() => OnRhino.Do(() =>
    {
        JsonObject settings = Starting(ObjectKind.Wall);
        settings["height"] = -1.0;
        Assert.That(new InsertView(Doc, ObjectKind.Wall, settings).Picture.Message, Is.Not.Empty);
    });

    [Test]
    public void TheValuesStayForTheNextObjectOfThatKind()
    {
        Type("_FloorSlab _Alignment=_Bottom 0,0 4,3 _Enter");
        Type("_FloorSlab 10,0 14,3 _Enter");
        Type("_FloorSlab _3Point 20,0 24,0 24,3 _Enter");
        Assert.That(Ids(ObjectKind.Slab).Select(s => Setting(s, "alignment")!.GetValue<string>()), Is.All.EqualTo("bottom"));
        // Another kind, and a script, start from the beginning.
        Type("_Wall 0,5 4,5 _Enter _Enter");
        Assert.That(Setting(Ids(ObjectKind.Wall).Single(), "alignment")!.GetValue<string>(), Is.Not.EqualTo("bottom"));
        Guid scripted = Make("_-FloorSlab 30,0 34,3 _Enter", ObjectKind.Slab);
        Assert.That(Setting(scripted, "alignment")!.GetValue<string>(), Is.EqualTo("top"));
    }

    [Test]
    public void AStyleThatIsGoneIsNotUsedAgain()
    {
        string own = "Own";
        OnRhino.Do(() => Models.For(Doc).Edit(CurvaLite.Core.Edits.AddStyle(StyleStore.AllOf(Doc, ObjectKind.Slab)[0].Named(own), ObjectKind.Slab)));
        Type("_FloorSlab _Style=Own 0,0 4,3 _Enter");
        Type("_Undo");
        OnRhino.Do(() => Models.For(Doc).Edit(CurvaLite.Core.Edits.DeleteStyle(own, ObjectKind.Slab)));
        Type("_FloorSlab 0,0 4,3 _Enter");
        Assert.That(Setting(Ids(ObjectKind.Slab).Single(), "style")!.GetValue<string>(), Is.Not.EqualTo(own));
    }

    [TestCase("_FloorSlab")]
    [TestCase("_Wall")]
    [TestCase("_Stair")]
    [TestCase("_Column")]
    [TestCase("_Railing")]
    [TestCase("_Space")]
    [TestCase("_SectionLine")]
    [TestCase("_GuideGrid")]
    [TestCase("_Table")]
    public void TheWindowIsThereWhileTheCommandRuns(string command)
    {
        Wall(0, 0, 4, 0);
        Wait(command);
        (int forms, bool isCurrent) = OnRhino.Now(() => (Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible), InsertWindow.Current is not null));
        OnRhino.StopCommand();
        Assert.That((forms, isCurrent), Is.EqualTo((1, true)));
        Assert.That(OnRhino.Get(() => (Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible), InsertWindow.Current is null)), Is.EqualTo((0, true)));
    }

    [Test]
    public void TheWindowToPlaceATableHasItsStyleItsObjectsItsNameAndItsDescription()
    {
        Wall(0, 0, 4, 0);
        Wait("_Table");
        try
        {
            (Type box, Type name, Type description) = OnRhino.Now(() => (
                InsertWindow.Current!.Settings.Control("dynamic")!.GetType(), InsertWindow.Current.Settings.Control("name")!.GetType(),
                InsertWindow.Current.Settings.Control("description")!.GetType()));
            Assert.That((box, name, description), Is.EqualTo((typeof(CheckBox), typeof(TextBox), typeof(TextBox))));
            Enter(ObjectKind.Table, "description", "Doors of level 1");
            Assert.That(OnRhino.Now(() => ((TextBox)InsertWindow.Current!.Settings.Control("description")!).Text), Is.EqualTo("Doors of level 1"));
        }
        finally
        {
            OnRhino.StopCommand();
        }
    }

    [Test]
    public void ThePanelTakesTheSettingsWhenItIsOpen()
    {
        OnRhino.Do(() => Panels.OpenPanel(typeof(InsertPanel).GUID));
        try
        {
            Assert.That(OnRhino.Get(() => InsertPanel.Open), Is.Not.Null);
            Wait("_FloorSlab");
            (int forms, Control inside, InsertView view) = OnRhino.Now(() => (
                Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible), InsertPanel.Open!.Inside, InsertWindow.Current!.View));
            OnRhino.StopCommand();
            Assert.That(forms, Is.Zero);
            Assert.That(inside, Is.SameAs(view));
            Assert.That(OnRhino.Get(() => InsertPanel.Open!.Inside), Is.Not.SameAs(view), "after the command");
        }
        finally
        {
            OnRhino.Do(() => Panels.ClosePanel(typeof(InsertPanel).GUID));
        }
    }

    [Test]
    public void TheSettingsMoveToThePanelAndBackWhileACommandRuns()
    {
        Wait("_FloorSlab");
        try
        {
            OnRhino.Now(() =>
            {
                Panels.OpenPanel(typeof(InsertPanel).GUID);
                return 0;
            });
            Until(() => InsertPanel.Open?.Inside == InsertWindow.Current!.View);
            Assert.That(OnRhino.Now(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
            OnRhino.Now(() =>
            {
                Panels.ClosePanel(typeof(InsertPanel).GUID);
                return 0;
            });
            Until(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible) == 1);
        }
        finally
        {
            OnRhino.StopCommand();
            OnRhino.Do(() => Panels.ClosePanel(typeof(InsertPanel).GUID));
        }
    }

    [Test]
    public void WhatIsTypedInTheWindowAtTheLastQuestionCounts()
    {
        Wait("_SectionLine 0,0 4,0 _Enter 2,3");
        OnRhino.Now(() =>
        {
            SettingField field = SettingField.Of(ObjectKind.Section).Single(f => f.Key == "reference");
            TextBox box = (TextBox)InsertWindow.Current!.Settings.Control("reference");
            box.Text = "Q";
            InsertWindow.Current.Settings.Commit(field, box);
            return 0;
        });
        RhinoApp.SendKeystrokes("", true);
        Until(() => !Command.InCommand());
        Assert.That(Setting(Ids(ObjectKind.Section).Single(), "reference")!.GetValue<string>(), Is.EqualTo("Q"));
    }

    /// <summary>The owner did not find how to make a slab from a curve, so the window offers it.</summary>
    [Test]
    public void TheWindowOffersTheWaysOfMakingAndAClickSwitches()
    {
        OnRhino.Do(() => Doc.Objects.AddCircle(new Rhino.Geometry.Circle(new Rhino.Geometry.Point3d(20, 20, 0), 1)));
        Wait("_FloorSlab 0,0");
        try
        {
            Assert.That(OnRhino.Now(() => Ways().Buttons.Select(b => b.Button.Text).ToArray()),
                Is.EqualTo(new[] { "Two corners", "Three points", "Curves", "Surfaces" }));
            Assert.That(Pressed(), Is.EqualTo("Two corners"));
            Press("Curves");
            Until(() => RhinoApp.CommandPrompt.StartsWith("Select closed curves for slabs", StringComparison.Ordinal));
            Assert.That(Pressed(), Is.EqualTo("Curves"));
            Press("Curves");
            Assert.That(Pressed(), Is.EqualTo("Curves"), "a second click does not let go");
            Press("Three points");
            Until(() => RhinoApp.CommandPrompt.StartsWith("Start of edge", StringComparison.Ordinal));
            Press("Surfaces");
            Until(() => RhinoApp.CommandPrompt.StartsWith("Select level surfaces for slabs", StringComparison.Ordinal));
            Press("Two corners");
            Until(() => RhinoApp.CommandPrompt.StartsWith("First corner of slab", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("0,0", true);
            Until(() => RhinoApp.CommandPrompt.StartsWith("Opposite corner", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("4,3", true);
            Until(() => RhinoApp.CommandPrompt.StartsWith("First corner of slab", StringComparison.Ordinal));
        }
        finally
        {
            OnRhino.StopCommand();
        }
        AssertVolume(Ids(ObjectKind.Slab).Single(), 12 * Thick);
    }

    /// <summary>The first corner is also the start of an edge, so nobody has to give it again.</summary>
    [Test]
    public void ThePointStaysWhenTheWayOfASlabChanges()
    {
        Wait("_FloorSlab 1,1");
        try
        {
            Press("Three points");
            Until(() => RhinoApp.CommandPrompt.StartsWith("End of edge", StringComparison.Ordinal));
            Press("Two corners");
            Until(() => RhinoApp.CommandPrompt.StartsWith("Opposite corner", StringComparison.Ordinal));
            Press("Three points");
            Until(() => RhinoApp.CommandPrompt.StartsWith("End of edge", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("5,1", true);
            Until(() => RhinoApp.CommandPrompt.StartsWith("Width", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("5,4", true);
            // The next slab starts with a point of its own.
            Until(() => RhinoApp.CommandPrompt.StartsWith("Start of edge", StringComparison.Ordinal));
        }
        finally
        {
            OnRhino.StopCommand();
        }
        Guid slab = Ids(ObjectKind.Slab).Single();
        AssertVolume(slab, 12 * Thick);
        Assert.That(OnRhino.Now(() => Doc.Objects.FindId(slab).Geometry.GetBoundingBox(true).Min.X), Is.EqualTo(1).Within(1e-6));
    }

    [TestCase("_Wall", "Curves", "Select curves for walls")]
    [TestCase("_CurtainWall", "Curves", "Select curves for curtain walls")]
    [TestCase("_Beam", "Curves", "Select curves for beams")]
    [TestCase("_Railing", "Curves", "Select curves for railings")]
    [TestCase("_Guide", "Curves", "Select curves for guides")]
    [TestCase("_Space", "Surfaces", "Select a level surface for a space")]
    [TestCase("_Tag", "One by one", "Select an object to tag")]
    public void EveryObjectWithMoreWaysOffersThem(string command, string way, string prompt)
    {
        Wall(0, 0, 4, 0);
        Wait(command);
        try
        {
            string first = Pressed();
            string before = OnRhino.Now(() => RhinoApp.CommandPrompt);
            Press(way);
            Until(() => RhinoApp.CommandPrompt.StartsWith(prompt, StringComparison.Ordinal));
            Assert.That(Pressed(), Is.EqualTo(way));
            Press(first);
            Until(() => RhinoApp.CommandPrompt == before);
        }
        finally
        {
            OnRhino.StopCommand();
        }
    }

    [Test]
    public void TheCommandLineMarksTheWayInTheWindowToo()
    {
        Wait("_FloorSlab _3Point");
        string pressed = Pressed();
        OnRhino.StopCommand();
        Assert.That(pressed, Is.EqualTo("Three points"));
    }

    [Test]
    public void TheCommandLineShowsWhatIsTypedInTheWindow()
    {
        Wait("_Wall");
        try
        {
            Enter(ObjectKind.Wall, "height", "3.5");
            Until(() => RhinoApp.CommandPrompt.Contains("Height=3.5", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("0,0", true);
            Until(() => RhinoApp.CommandPrompt.StartsWith("Next point", StringComparison.Ordinal));
            RhinoApp.SendKeystrokes("4,0", true);
            Until(() => Doc.Objects.Any(o => ObjectRecord.Read(o)?.Kind == ObjectKind.Wall));
        }
        finally
        {
            OnRhino.StopCommand();
        }
        Assert.That(Setting(Ids(ObjectKind.Wall).Single(), "height")!.GetValue<double>(), Is.EqualTo(3.5));
    }

    [Test]
    public void AValueThatCannotBeIsNotKept()
    {
        Wait("_Wall");
        string shown;
        try
        {
            Enter(ObjectKind.Wall, "height", "0");
            shown = OnRhino.Now(() => ((TextBox)InsertWindow.Current!.Settings.Control("height")).Text);
        }
        finally
        {
            OnRhino.StopCommand();
        }
        Assert.That(shown, Is.Empty, "automatic, as before");
        Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText), Does.Contain("eight"), "it says why");
        Type("_Wall 0,0 4,0 _Enter _Enter");
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(1));
    }

    [Test]
    public void ThePanelIsUsedInTheNextFileToo()
    {
        OnRhino.Do(() => Panels.OpenPanel(typeof(InsertPanel).GUID));
        try
        {
            NewModel(UnitSystem.Meters);
            Wait("_Wall");
            (int forms, bool isInPanel) = OnRhino.Now(() => (Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible),
                InsertPanel.Open?.Inside == InsertWindow.Current!.View && Panels.GetPanel<InsertPanel>(Doc) == InsertPanel.Open));
            OnRhino.StopCommand();
            Assert.That((forms, isInPanel), Is.EqualTo((0, true)));
        }
        finally
        {
            OnRhino.Do(() => Panels.ClosePanel(typeof(InsertPanel).GUID));
        }
    }

    /// <summary>Windows does not make a window as low as one with all its groups folded.</summary>
    [Test]
    public void TheDockButtonStaysLowWhenEverythingIsFolded()
    {
        static int Height() => OnRhino.Now(() =>
            Application.Instance.Windows.OfType<SettingsForm>().Single(f => f.Visible).Children.OfType<Button>().Single(b => b.Text == "Dock").Height);
        Wait("_FloorSlab");
        int open = Height();
        OnRhino.Now(() =>
        {
            InsertView view = InsertWindow.Current!.View;
            foreach (var group in view.Settings.Groups)
            {
                group.Expanded = false;
            }
            view.Preview.Expanded = false;
            return 0;
        });
        Thread.Sleep(500);
        int folded = Height();
        OnRhino.StopCommand();
        Assert.That(folded, Is.EqualTo(open).Within(4));
    }

    [Test]
    public void TheWindowComesBackWhereItWasLeft()
    {
        Eto.Drawing.Point left = default;
        Wait("_Wall");
        OnRhino.Now(() =>
        {
            SettingsForm form = Application.Instance.Windows.OfType<SettingsForm>().Single(f => f.Visible);
            left = form.Location = new Eto.Drawing.Point((int)Screen.PrimaryScreen.WorkingArea.X + 140, (int)Screen.PrimaryScreen.WorkingArea.Y + 60);
            return 0;
        });
        OnRhino.StopCommand();
        Eto.Drawing.Point? kept = OnRhino.Get(() => Places.Kept);
        Wait("_FloorSlab");
        Eto.Drawing.Point next = OnRhino.Now(() => Application.Instance.Windows.OfType<SettingsForm>().Single(f => f.Visible).Location);
        OnRhino.StopCommand();
        Assert.That(Math.Abs(next.X - left.X) + Math.Abs(next.Y - left.Y), Is.LessThan(3), $"left at {left}, kept {kept}, next {next}");
    }

    /// <summary>Rhino adds the sentence itself after the first object.</summary>
    [TestCase("_Tag", true)]
    [TestCase("_Tag _Point", false)]
    public void TheQuestionSaysOnceThatEnterEndsIt(string command, bool picksFirst)
    {
        Wall(0, 0, 4, 0);
        Wait(command);
        if (picksFirst)
        {
            RhinoApp.SendKeystrokes("_SelAll", true);
            Until(() => RhinoApp.CommandPrompt.Contains("Press Enter when done", StringComparison.Ordinal));
        }
        string asked = OnRhino.Now(() => RhinoApp.CommandPrompt);
        OnRhino.StopCommand();
        Assert.That(asked.Split("Press Enter when done"), Has.Length.EqualTo(2), asked);
    }

    [Test]
    public void AWindowThatWasOnAScreenThatIsGoneComesBack() => OnRhino.Do(() =>
    {
        Eto.Drawing.RectangleF screen = Screen.PrimaryScreen.WorkingArea;
        Eto.Drawing.Point place = Places.OnScreen(new Eto.Drawing.Point(90000, 90000), new Eto.Drawing.Size(300, 400));
        Assert.That(Screen.Screens.Any(s => s.WorkingArea.Contains(new Eto.Drawing.RectangleF(place.X, place.Y, 300, 400))), Is.True, $"{place} {screen}");
    });

    private static WayRow Ways() => InsertWindow.Current!.View.Ways!;

    private static string Pressed() => OnRhino.Now(() => Ways().Buttons.Single(b => b.Button.Checked).Button.Text);

    /// <summary>Click a way of making in the window.</summary>
    private static void Press(string way) => OnRhino.Now(() =>
    {
        ToggleButton button = Ways().Buttons.Single(b => b.Button.Text == way).Button;
        button.Checked = !button.Checked;
        return 0;
    });

    private static void Enter(ObjectKind kind, string key, string typed) => OnRhino.Now(() =>
    {
        TextBox box = (TextBox)InsertWindow.Current!.Settings.Control(key);
        box.Text = typed;
        InsertWindow.Current.Settings.Commit(SettingField.Of(kind).Single(f => f.Key == key), box);
        return 0;
    });

    [TestCase("_-FloorSlab", "First corner of slab ( 3Point  FromCurves  FromSurface  ")]
    [TestCase("_-Wall", "Start of wall ( FromCurves  ")]
    [TestCase("_-Space", "Point in a room ( FromCurves  FromSurfaces  ")]
    public void TheWaysOfMakingItComeBeforeTheSettings(string command, string prompt)
    {
        Type($"{command} _Enter");
        Assert.That(History, Does.Contain(prompt));
    }

    /// <summary>Start a command and leave it waiting for its first answer.</summary>
    private static void Wait(string command)
    {
        RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, command, true));
        // What is asked in the same moment waits until the command is done.
        Thread.Sleep(500);
        Until(() => Command.InCommand() && InsertWindow.Current is not null);
    }

    private static void Until(Func<bool> isSo)
    {
        for (int i = 0; !OnRhino.Now(isSo); i++)
        {
            Assert.That(i, Is.LessThan(100), "it takes too long");
            Thread.Sleep(50);
        }
    }
}
