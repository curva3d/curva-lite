using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using CurvaLite.Commands;
using NUnit.Framework;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.PlugIns;
using Rhino.UI;

namespace CurvaLite.Tests;

/// <summary>The toolbars and the menu, as docs/behaviour/25-toolbar-and-menu.md says.</summary>
public sealed class ToolbarTests : TagsTest
{
    /// <summary>The commands without a button, and why.</summary>
    private static readonly Dictionary<string, string> WithoutButton = new()
    {
        ["MoveObjectPoint"] = "the mouse starts it on a control point",
        ["RoofAdd"] = "superseded by RoofAddBoundary, which takes any closed curve; kept for scripts",
        ["RoofSubtract"] = "superseded by RoofSubtractBoundary, which takes any closed curve; kept for scripts",
    };

    private static readonly string[] Objects =
        ["Wall", "CurtainWall", "Beam", "Column", "Door", "Window", "Opening", "Stair", "Railing", "FloorSlab", "Roof", "Space", "Tag", "Guide", "Furniture", "Element"];

    private static ToolbarPlan Saved => ToolbarPlan.Saved;

    private static Command[] Commands() => OnRhino.Get(() => PlugIn.Find(typeof(CurvaLitePlugIn).Assembly).GetCommands());

    [Test]
    public void EveryButtonAndMenuEntryRunsACommandOfCurvaLite()
    {
        string[] commands = [.. Commands().Select(c => c.EnglishName)];
        Assert.Multiple((Action)(() =>
        {
            foreach (ToolbarPlan.Macro macro in Saved.Macros.Values)
            {
                // It starts by cancelling what runs, and asks with windows, so without the minus of a script.
                Assert.That(macro.Script, Does.Match(@"^! _[A-Z]\w+( _\w+)?$"), macro.Name);
                Assert.That(commands, Does.Contain(macro.Command), macro.Name);
                Assert.That(OnRhino.Get(() => Command.IsCommand(macro.Command)), Is.True, macro.Name);
            }
        }));
    }

    [Test]
    public void EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot()
    {
        string[] buttons = [.. Saved.Buttons.SelectMany(b => new[] { b.Left, b.Right }).OfType<ToolbarPlan.Macro>().Select(m => m.Command).Distinct()];
        string[] entries = [.. Saved.MenuEntries.Select(m => m.Command).Distinct()];
        string[] wanted = [.. Commands().Select(c => c.EnglishName).Except(WithoutButton.Keys)];
        Assert.That(buttons, Is.EquivalentTo(wanted), "buttons");
        Assert.That(entries, Is.EquivalentTo(wanted), "menu");
    }

    [Test]
    public void WhatHasNoButtonIsNotOfferedWhileTyping()
    {
        Assert.Multiple((Action)(() =>
        {
            foreach (Command command in Commands())
            {
                bool isHidden = command.GetType().GetCustomAttribute<CommandStyleAttribute>()?.Styles.HasFlag(Style.Hidden) == true;
                Assert.That(isHidden, Is.EqualTo(WithoutButton.ContainsKey(command.EnglishName)), command.EnglishName);
            }
        }));
    }

    [Test]
    public void EveryMacroIsInTheMenuOnceAndOnAButton()
    {
        Assert.That(Saved.MenuEntries, Is.EquivalentTo(Saved.Macros.Values));
        Assert.That(Saved.Buttons.SelectMany(b => new[] { b.Left, b.Right }).OfType<ToolbarPlan.Macro>().Distinct(), Is.EquivalentTo(Saved.Macros.Values));
        Assert.That(Saved.Macros.Values.Select(m => m.Name), Is.Unique);
        Assert.That(Saved.AllIds, Is.Unique);
    }

    [Test]
    public void EveryRowStartsWithTheButtonThatOpensIt()
    {
        foreach (ToolbarPlan.Button button in Saved.Buttons.Where(b => b.Row is not null))
        {
            ToolbarPlan.Button first = Saved.Buttons.First(b => b.Bar == button.Row);
            Assert.That((first.Left, first.Right), Is.EqualTo((button.Left, button.Right)), Saved.Bars[button.Row!]);
        }
        // No row is without a button that opens it.
        Assert.That(Saved.Bars.Keys.Except(Saved.Tabs), Is.EquivalentTo(Saved.Buttons.Select(b => b.Row).OfType<string>()));
    }

    [Test]
    public void TheRightClickIsForStylesAndTheTooltipNamesBothClicks()
    {
        foreach (ToolbarPlan.Button button in Saved.Buttons.Where(b => b.Right is not null))
        {
            Assert.That(button.Right!.Command, Does.EndWith("Styles").Or.EqualTo("StyleProperties"));
            Assert.That(button.Left.Tip, Does.StartWith("Left click: ").And.EndsWith("Right click: " + button.Right.Tip));
        }
        // Nobody finds the row behind a button without being told.
        Assert.That(Saved.Buttons.Where(b => b.Row is not null).Select(b => b.Left.Tip), Is.Not.Empty.And.All.Contain(". Hold: "));
        Assert.That(Saved.Named("Slab from two corners").Tip, Does.Contain("Hold: Slab from three points, Slab from curves, Slab from surfaces and more."));
        Assert.That(Saved.Macros.Values.Select(m => m.Tip), Is.All.Not.Empty);
        Assert.That(Saved.Buttons.Where(b => b.Right is null).Select(b => b.Left.Tip), Is.All.Not.Contain("Right click"));
    }

    /// <summary>
    /// Rhino keeps what a user changed in a toolbar by these IDs. With others, an update would put a second toolbar beside
    /// the one that the user changed.
    /// </summary>
    [Test]
    public void TheIdsStayTheSameInEveryVersion()
    {
        Assert.That(Saved.FileId, Is.EqualTo("a292c50a-228e-b988-0a18-e4316cc375dc"));
        Assert.That(Saved.Named("Wall").Id, Is.EqualTo("6d649ace-73d6-e98b-d17e-8729ce5f3d87"));
        Assert.That(Saved.Named("Wall styles").Id, Is.EqualTo("dd5804d8-f8f6-c39e-5487-5669273c4c76"));
    }

    [Test]
    public void RhinoLoadsTheFileByItself()
    {
        ToolbarFile[] files = OnRhino.Get(() => RhinoApp.ToolbarFiles.Where(f => f.Name == "CurvaLite").ToArray());
        Assert.That(files, Has.Length.EqualTo(1));
        Assert.That(Path.GetFullPath(files[0].Path), Is.EqualTo(Path.GetFullPath(ToolbarPlan.File)).IgnoreCase);
        Assert.That(OnRhino.Get(() => files[0].ToolbarCount), Is.EqualTo(Saved.Bars.Count));
    }

    /// <summary>Rhino says on the command line when it shows a toolbar. The answer of the script itself is always yes.</summary>
    [Test]
    public void ACommandBringsTheToolbarBack()
    {
        Type("CurvaLiteToolbar");
        // The toolbar comes when the command has ended.
        string said = "";
        for (int i = 0; i < 50 && !said.Contains("shown in"); i++)
        {
            Thread.Sleep(200);
            said = OnRhino.Get(() => RhinoApp.CommandHistoryWindowText);
        }
        Assert.That(said, Does.Contain("Toolbar 'CurvaLite.Objects' shown"));
        Assert.That(OnRhino.Get(() => RhinoApp.ToolbarFiles.Count(f => f.Name == "CurvaLite")), Is.EqualTo(1));
    }

    [Test]
    public void TheMenuIsInRhinosMenuBarWithEveryEntry()
    {
        string[] found = OnRhino.Get(() =>
        {
            nint bar = GetMenu(RhinoApp.MainWindowHandle());
            int[] ours = [.. Enumerable.Range(0, GetMenuItemCount(bar)).Where(i => Text(bar, i) == "Curva Lite")];
            Assert.That(ours, Has.Length.EqualTo(1), "one menu");
            return Entries(GetSubMenu(bar, ours[0])).ToArray();
        });
        Assert.That(found, Is.EqualTo(Saved.MenuEntries.Select(m => m.Name)));
    }

    private static IEnumerable<string> Entries(nint menu)
    {
        for (int i = 0; i < GetMenuItemCount(menu); i++)
        {
            nint inner = GetSubMenu(menu, i);
            foreach (string name in inner != 0 ? Entries(inner) : [Text(menu, i)])
            {
                if (name.Length > 0)
                {
                    yield return name;
                }
            }
        }
    }

    private static string Text(nint menu, int place)
    {
        StringBuilder text = new(200);
        _ = GetMenuString(menu, place, text, text.Capacity, 0x400);
        return text.ToString();
    }

    [DllImport("user32.dll")]
    private static extern nint GetMenu(nint window);

    [DllImport("user32.dll")]
    private static extern int GetMenuItemCount(nint menu);

    [DllImport("user32.dll")]
    private static extern nint GetSubMenu(nint menu, int place);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetMenuString(nint menu, int place, StringBuilder text, int length, uint how);

    /// <summary>Run a button, and give the answers that a user would give next.</summary>
    private void Press(string name, string answers) => Type($"{Saved.Named(name).Script[2..]} {answers}");

    [TestCase("Wall", "0,0 4,0 _Enter _Enter", "Wall")]
    [TestCase("Curtain wall", "0,0 4,0 _Enter", "CurtainWall")]
    [TestCase("Beam", "0,0,3 4,0,3 _Enter", "Beam")]
    [TestCase("Column", "0,0 _Enter _Enter", "Column")]
    [TestCase("Door", "0,0 1,0 0,1 _Enter", "Door")]
    [TestCase("Window", "0,0 1,0 0,1 _Enter", "Window")]
    [TestCase("Opening", "0,0 1,0 _Enter", "Opening")]
    [TestCase("Stair", "0,0 10,0 _Enter", "Stair")]
    [TestCase("Railing", "0,0 4,0 _Enter _Enter", "Railing")]
    [TestCase("Slab from two corners", "0,0 4,3 _Enter", "Slab")]
    [TestCase("Slab from three points", "0,0 4,0 4,3 _Enter", "Slab")]
    [TestCase("Roof from two corners", "0,0 4,3 _Enter", "Roof")]
    [TestCase("Roof from three points", "0,0 4,0 4,3 _Enter", "Roof")]
    [TestCase("Guide", "0,0 4,0 _Enter", "Guide")]
    [TestCase("Section line", "0,0 4,0 _Enter 2,3 _Enter", "Section")]
    public void AButtonMakesItsObjectFromPoints(string button, string answers, string kind)
    {
        OneAction(() => Press(button, answers));
        Assert.That(Ids(Enum.Parse<ObjectKind>(kind)), Has.Length.EqualTo(1));
    }

    [TestCase("Wall from curves", false, "Wall", 4)]
    [TestCase("Curtain wall from curves", false, "CurtainWall", 4)]
    [TestCase("Beam from curves", false, "Beam", 4)]
    [TestCase("Guide from curves", false, "Guide", 1)]
    [TestCase("Slab from curves", false, "Slab", 1)]
    [TestCase("Slab from surfaces", true, "Slab", 1)]
    [TestCase("Space from curves", false, "Space", 1)]
    [TestCase("Space from surfaces", true, "Space", 1)]
    public void AButtonMakesItsObjectFromWhatIsPicked(string button, bool isSurface, string kind, int count)
    {
        Guid picked = OnRhino.Get(() => isSurface
            ? Doc.Objects.AddSurface(new PlaneSurface(Plane.WorldXY, new Interval(0, 4), new Interval(0, 3)))
            : Doc.Objects.AddRectangle(new Rectangle3d(Plane.WorldXY, 4, 3)));
        // The slabs go on with a next one.
        OneAction(() => Press(button, $"_SelID {picked} _Enter _Enter" + (kind == "Guide" ? " _Enter" : "")));
        Assert.That(Ids(Enum.Parse<ObjectKind>(kind)), Has.Length.EqualTo(count));
    }

    [Test]
    public void TheRailingButtonForCurvesMakesOneAlongTheCurve()
    {
        Guid picked = OnRhino.Get(() => Doc.Objects.AddPolyline([new Point3d(0, 0, 0), new Point3d(4, 0, 0), new Point3d(4, 3, 0)]));
        OneAction(() => Press("Railing from curves", $"_SelID {picked} _Enter _Enter"));
        Assert.That(Ids(ObjectKind.Railing), Has.Length.EqualTo(1));
    }

    [Test]
    public void TheSlabButtonsChangeASlab()
    {
        Press("Slab from two corners", "0,0 4,4 _Enter");
        Guid slab = Ids(ObjectKind.Slab).Single();
        double whole = Volume(slab);
        Guid hole = OnRhino.Get(() => Doc.Objects.AddRectangle(new Rectangle3d(Plane.WorldXY, new Interval(1, 2), new Interval(1, 2))));
        OneAction(() => Press("Subtract boundary from slab", $"_SelID {slab} _Enter _SelID {hole} _Enter"));
        Assert.That(Volume(slab), Is.EqualTo(whole * 15 / 16).Within(1e-6));
        OneAction(() => Press("Add boundary to slab", $"_SelID {slab} _Enter _SelID {hole} _Enter"));
        Assert.That(Volume(slab), Is.EqualTo(whole).Within(1e-6));
    }

    [Test]
    public void TheOtherButtonsOfTheRowsStartInTheirWay()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Wall(4, 0, 4, 3);
        Wall(4, 3, 0, 3);
        Wall(0, 3, 0, 0);
        OneAction(() => Press("Space", "2,1.5 _Enter _Enter"));
        OneAction(() => Press("Tag at a point", $"_SelID {wall} 2,-2 _Enter"));
        Select(wall);
        OneAction(() => Press("Tag", "_Enter"));
        OneAction(() => Press("Guide grid", "0,0 8,8"));
        Assert.That((Ids(ObjectKind.Space).Length, Ids(ObjectKind.Tag).Length), Is.EqualTo((1, 2)));
        Assert.That(Ids(ObjectKind.Guide), Has.Length.GreaterThan(2));
    }

    /// <summary>Rhino itself draws the icons here, at the sizes that it uses them.</summary>
    [TestCase(16)]
    [TestCase(24)]
    [TestCase(32)]
    public void TheIconsCanBeToldApartInLightAndDark(int size)
    {
        foreach (Func<ToolbarPlan.Macro, string> look in new Func<ToolbarPlan.Macro, string>[] { m => m.Light.ToString(), m => m.Dark.ToString() })
        {
            (string Name, int[] Pixels)[] all = OnRhino.Get(() => Saved.Macros.Values.Select(m => (m.Name, Pixels(look(m), size))).ToArray());
            foreach ((string name, int[] pixels) in all)
            {
                Assert.That(pixels.Count(p => (p >>> 24) > 128), Is.GreaterThan(size * size / 10), $"{name} is nearly empty");
                foreach ((string other, int[] others) in all.Where(a => string.CompareOrdinal(a.Name, name) > 0))
                {
                    int different = pixels.Zip(others).Count(p => Distance(p.First, p.Second) > 60);
                    Assert.That(different, Is.GreaterThanOrEqualTo(size / 4), $"{name} and {other} look the same at {size}");
                }
            }
        }
    }

    private static int Distance(int a, int b) => Enumerable.Range(0, 4).Max(i => Math.Abs(((a >> (i * 8)) & 255) - ((b >> (i * 8)) & 255)));

    private static int[] Pixels(string svg, int size)
    {
        using System.Drawing.Bitmap picture = DrawingUtilities.BitmapFromSvg(svg, size, size);
        return [.. Enumerable.Range(0, size * size).Select(i => picture.GetPixel(i % size, i / size).ToArgb())];
    }

    [Test]
    public void EveryObjectHasAButtonForItsFirstWay() =>
        Assert.That(Saved.Buttons.Where(b => Saved.Tabs.Contains(b.Bar)).Select(b => b.Left.Command), Is.SupersetOf(Objects));
}
