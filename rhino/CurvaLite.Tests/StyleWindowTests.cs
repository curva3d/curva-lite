using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.Tests;

/// <summary>The steps that make door and window styles, the list of their parts, and the named sizes of windows.</summary>
public sealed class StyleWindowTests : WindowsTest
{
    private static void InDoors(bool yes, Action<DoorsDialog, StyleDraft> use) =>
        InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft) { Ask = _ => yes }, use);

    private static DoorStyle Door(string name) =>
        OnRhino.Get(() => (DoorStyle)StyleStore.AllOf(Doc, ObjectKind.Door).Single(s => s.Name == name));

    private static void Answering(Func<StyleWizard, IStyle?> answer, Action act)
    {
        DoorsDialog.ShowSteps = answer;
        WindowsDialog.ShowSteps = answer;
        try
        {
            act();
        }
        finally
        {
            DoorsDialog.ShowSteps = null;
            WindowsDialog.ShowSteps = null;
        }
    }

    [Test]
    public void NewWindowStyleAsksTheKindThePartsAndTheSizesWithAPicture() => Answering(
        w =>
        {
            Assert.That(w.Title, Is.EqualTo("New window style, step 1 of 3: Kind"));
            Assert.That(w.Picture.Message, Is.Empty);
            Assert.That(w.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(0), "the picture of the new style");
            w.SetName("one leaf");
            w.Next();
            Assert.That((w.Step, w.Message), Is.EqualTo((1, "There is already a style named “one leaf”.")));
            w.SetName("Wide");
            w.ChooseKind("Two leaves, hinged at the sides");
            w.Next();
            Assert.That(w.Step, Is.EqualTo(2));
            w.Tick("Glass", false);
            w.Tick("Exterior sill", false);
            w.Next();
            Assert.That(w.Sizes, Does.Contain("Width").And.Not.Contain("Glass thickness"));
            w.TypeSize("Width", "wide");
            Assert.That(w.Message, Does.Contain("is not a length"));
            w.TypeSize("Width", "1800 mm");
            w.Back();
            w.Next();
            w.Next();
            return w.Made;
        },
        () =>
        {
            OneAction(() => InWindow((w, draft) =>
            {
                w.NewStyle();
                Assert.That(draft.Error, Is.Null);
                Assert.That(w.Chosen!.Name, Is.EqualTo("Wide"));
            }));
            WindowStyle made = Starting("Wide");
            Assert.That((made.Width, made.Glass, made.ExteriorSill), Is.EqualTo((1.8, (bool?)false, false)));
            Assert.That(made.Leaves, Is.EqualTo(new[] { "side_start", "side_end" }));
        });

    [Test]
    public void TheStepsChangeADoorStyleAndCancelLeavesTheStylesAsTheyAre()
    {
        Answering(_ => null, () => InDoors(true, (w, draft) =>
        {
            w.NewStyle();
            w.EditSteps();
            Assert.That(draft.Edits, Is.Empty);
        }));
        Answering(
            w =>
            {
                Assert.That(w.Title, Is.EqualTo("Door style, step 1 of 3: Kind"));
                w.Next();
                w.Tick("Stop", false);
                w.Next();
                Assert.That(w.Sizes, Does.Not.Contain("Stop width"));
                w.TypeSize("Width", "1100 mm");
                return w.Made;
            },
            () => InDoors(true, (w, draft) =>
            {
                w.Select("Hinged");
                w.EditSteps();
                Assert.That(draft.Error, Is.Null);
            }));
        DoorStyle style = Door("Hinged");
        Assert.That((style.StopWidth, style.Sizes[0].Width), Is.EqualTo((0.0, 1.1)));
    }

    [Test]
    public void ThePartsOfADoorStyleAreAListWhereTheyAreLeftOutAndAddedAgain()
    {
        InDoors(true, (w, draft) =>
        {
            StylePartList parts = w.PartList!;
            Assert.That(parts.Listed, Is.EqualTo(new[] { "General", "Frame", "Stop", "Leaf", "Handle", "Blocks" }));
            Assert.That((w.IsShown("size_width"), w.IsShown("frame_width")), Is.EqualTo((true, false)));
            Assert.That(parts.Can, Is.EqualTo((false, false)), "General is not a part to leave out");
            parts.Choose("Frame");
            Assert.That((w.IsShown("size_width"), w.IsShown("frame_width")), Is.EqualTo((false, true)));
            parts.Press(false);
            Assert.That(draft.Error, Is.Null);
            Assert.That(parts.Listed, Does.Contain("Frame (left out)"));
            Assert.That((w.IsShown("frame_width"), parts.Can), Is.EqualTo((false, (true, false))));
            parts.Press(true);
            Assert.That((w.IsShown("frame_width"), parts.Can), Is.EqualTo((true, (false, true))));
            parts.Choose("Stop");
            parts.Press(false);
            Assert.That(draft.Error, Is.Null);
            parts.Choose("Handle");
            parts.Press(false);
            Assert.That((w.IsShown("handle_height"), parts.Can), Is.EqualTo((false, (true, false))));
        });
        DoorStyle style = Door("Hinged");
        Assert.That((style.Frame != false, style.StopWidth, style.Handle), Is.EqualTo((true, 0.0, false)));
    }

    [Test]
    public void TheFrameStaysWhenTheAnswerIsNoAndEveryPartOfAWindowCanBeChosen()
    {
        InDoors(false, (w, draft) =>
        {
            w.PartList!.Choose("Frame");
            w.PartList.Press(false);
            Assert.That(draft.Edits, Is.Empty);
            Assert.That(w.IsShown("frame_width"), Is.True);
        });
        InWindow((w, draft) =>
        {
            foreach (string title in w.PartList!.Listed.ToArray())
            {
                w.PartList.Choose(title.Replace(" (left out)", ""));
                Assert.That(draft.Error, Is.Null, title);
            }
            // Bars on the leaf: a style with them uses the casement that has its bars on the leaf, so the starting glass is
            // no longer refused for them, and their width is shown.
            w.PartList.Choose("Glazing bars");
            w.PartList.Press(true);
            Assert.That(draft.Error, Is.Null);
            Assert.That(w.IsShown("bar_width"), Is.True);
        });
    }

    /// <summary>A value that is on no page can never be changed, as the opening kind was in the package of 0.1.5 before it was tried by hand.</summary>
    [Test]
    public void EveryValueOfADoorOrWindowStyleIsOnAPage()
    {
        InDoors(true, (w, _) =>
        {
            Assert.That(w.Unreachable, Is.Empty);
            w.PartList!.Choose("Leaf");
            Assert.That(w.IsShown("opening"), Is.True);
        });
        InWindow((w, _) =>
        {
            Assert.That(w.Unreachable, Is.Empty);
            Assert.That(w.IsShown("opening"), Is.True, "on the first page");
        });
    }

    [TestCase("Double swing", "double_swing")]
    [TestCase("Sliding", "sliding")]
    [TestCase("Folding", "folding")]
    [TestCase("Pocket", "pocket")]
    public void TheStepsMakeEveryKindOfDoor(string name, string kind)
    {
        Wall(0, 0, 4, 0);
        Answering(w => Finished(w, name), () => InDoors(true, (w, draft) =>
        {
            w.NewStyle();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(Door("Tried").Opening, Is.EqualTo(kind));
        Make("_-Door _Style=Tried 2,0 2,1 _Enter", ObjectKind.Door);
        AssertRight();
    }

    [TestCase("Two sliding sashes", "sliding")]
    [TestCase("Hung", "hung")]
    [TestCase("Top and bottom hung", "top_bottom_hung")]
    public void TheStepsMakeEveryKindOfWindow(string name, string kind)
    {
        Wall(0, 0, 4, 0);
        Answering(w => Finished(w, name), () => InWindow((w, draft) =>
        {
            w.NewStyle();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(Starting("Tried").Opening, Is.EqualTo(kind));
        Guid window = Window(2, 0, "_Style=Tried");
        // The tests' windows are 0.9 m above the floor. Theirs stood as much too high, and the wall had no hole there.
        Assert.That(Box(window).Min.Z, Is.EqualTo(0.9).Within(0.05));
        AssertRight();
    }

    [TestCase("Awning", 1)]
    [TestCase("Hopper", -1)]
    public void AWindowThatTheStepsMakeOpensWithItsAperture(string name, int way)
    {
        Wall(0, 0, 6, 0);
        Answering(w => Finished(w, name), () => InWindow((w, draft) =>
        {
            w.NewStyle();
            Assert.That(draft.Error, Is.Null);
        }));
        double Sash(Guid window) => PartsOf(window, "Sash").Min(b => b.Min.Z);
        double shut = Sash(Window(2, 0, "_Style=Tried"));
        double open = Sash(Window(4, 0, "_Style=Tried _Aperture=50"));
        Assert.That((open - shut) * way, Is.GreaterThan(0.1));
        AssertRight();
    }

    private static IStyle? Finished(StyleWizard w, string kind)
    {
        w.SetName("Tried");
        w.ChooseKind(kind);
        Assert.That(w.Picture.Message, Is.Empty);
        w.Next();
        w.Next();
        return w.Made;
    }

    [Test]
    public void AWindowStyleHasNamedSizesAndItsWindowsFollowThem()
    {
        Wall(0, 0, 4, 0);
        Guid window = Window(2, 0);
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(OneLeaf);
            Assert.That(w.IsShown("size_name"), Is.False, "the first size has no name of its own");
            w.DeleteSize();
            Assert.That(w.Message, Does.Contain("stays"));
            w.AddSize();
            w.Type("size_name", "Tall");
            w.Type("size_height", "1800 mm");
            Assert.That(draft.Error, Is.Null);
        }));
        ChangeWindow(window, "profile", "Tall");
        AssertFrame(window, 1.4, 2.6, 0.9, 2.7);
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(OneLeaf);
            w.SelectSize(1);
            w.Type("size_height", "1500 mm");
            Assert.That(draft.Error, Is.Null);
        }));
        AssertFrame(window, 1.4, 2.6, 0.9, 2.4);
    }

    [Test]
    public void PicturesOfTheStyleWindowsAndTheSteps()
    {
        _ = Folder;
        foreach ((ObjectKind kind, int width) in new[] { (ObjectKind.Door, 900), (ObjectKind.Window, 900), (ObjectKind.Window, 560) })
        {
            Form form = null!;
            OnRhino.Do(() =>
            {
                using PreviewConduit preview = new(Doc);
                StyleDraft draft = new(Models.For(Doc), preview, kind);
                StylesWindow dialog = kind == ObjectKind.Door ? new DoorsDialog(Doc, draft) : new WindowsDialog(Doc, draft);
                Control content = dialog.Content;
                dialog.Content = null;
                form = new Form { Content = content, ClientSize = new Eto.Drawing.Size(width, 640), ShowActivated = false, Title = dialog.Title };
                form.Show();
            });
            Picture(form, $"styles-{kind}-{width}.png");
        }
        for (int step = 1; step <= 3; step++)
        {
            Form form = null!;
            OnRhino.Do(() =>
            {
                using PreviewConduit preview = new(Doc);
                StyleDraft draft = new(Models.For(Doc), preview, ObjectKind.Window);
                using WindowsDialog dialog = new(Doc, draft);
                WindowsDialog.ShowSteps = w =>
                {
                    for (int i = 1; i < step; i++)
                    {
                        w.Next();
                    }
                    Control content = w.Content;
                    w.Content = null;
                    form = new Form { Content = content, ClientSize = new Eto.Drawing.Size(420, 520), ShowActivated = false };
                    form.Show();
                    return null;
                };
                dialog.NewStyle();
                WindowsDialog.ShowSteps = null;
            });
            Picture(form, $"style-steps-{step}.png");
        }
    }
}
