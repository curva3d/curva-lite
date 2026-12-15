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
    private static readonly ObjectKind[] Kinds = Enum.GetValues<ObjectKind>();

    private static JsonObject Starting(ObjectKind kind) => kind == ObjectKind.Table
        ? new JsonObject { ["style"] = StyleStore.AllOf(Doc, kind)[0].Name, ["dynamic"] = true, ["scale"] = 100.0 } : SettingField.Starting(kind);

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
        Assert.That(slab, Is.EqualTo(new[] { "General", "Geometry", "Location" }));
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
            foreach (ObjectKind kind in Kinds)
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
        Type("_FloorSlab _Elevation=1 0,0 4,3");
        Type("_FloorSlab 10,0 14,3");
        Type("_FloorSlab _3Point 20,0 24,0 24,3");
        Assert.That(Ids(ObjectKind.Slab).Select(s => Setting(s, "elevation")!.GetValue<double>()), Is.All.EqualTo(1));
        // Another kind, and a script, start from the beginning.
        Type("_Wall 0,5 4,5 _Enter _Enter");
        Assert.That(Setting(Ids(ObjectKind.Wall).Single(), "elevation")!.GetValue<double>(), Is.Zero);
        Guid scripted = Make("_-FloorSlab 30,0 34,3", ObjectKind.Slab);
        Assert.That(Setting(scripted, "elevation")!.GetValue<double>(), Is.Zero);
    }

    [Test]
    public void AStyleThatIsGoneIsNotUsedAgain()
    {
        string own = "Own";
        OnRhino.Do(() => Models.For(Doc).Edit(CurvaLite.Core.Edits.AddStyle(StyleStore.AllOf(Doc, ObjectKind.Slab)[0].Named(own), ObjectKind.Slab)));
        Type("_FloorSlab _Style=Own 0,0 4,3");
        Type("_Undo");
        OnRhino.Do(() => Models.For(Doc).Edit(CurvaLite.Core.Edits.DeleteStyle(own, ObjectKind.Slab)));
        Type("_FloorSlab 0,0 4,3");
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
        Wait("_SectionLine 0,0 4,0 2,3");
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
