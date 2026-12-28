using CurvaLite.UI;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Render;

namespace CurvaLite.Tests;

/// <summary>The stair styles and their window, and the hole that a stair needs in a slab.</summary>
public sealed class StairStyleTests : StairsTest
{
    [Test]
    public void AFileStartsWithOneStyle()
    {
        Assert.That(StyleNames(ObjectKind.Stair), Is.EqualTo(new[] { StairStyleName }));
        Type("_-StairStyles");
        Assert.That(History, Does.Contain($"{StairStyleName}: 0.15 m"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        Guid stair = TwoFlights();
        double volume = Volume(stair);
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Stair styles"));
            foreach ((string key, string typed) in new[] { ("slab_thickness", "200 mm"), ("shows_arrow", "No"), ("shows_numbers", "No"), ("comfort_rule", "No") })
            {
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
            }
        }));
        Assert.That(StyleNamed(StairStyleName), Is.EqualTo(new StairStyle(StairStyleName, 0.2, false, false, false)));
        Assert.That(Volume(stair), Is.GreaterThan(volume + 0.1));
        OneAction(() => PanelTests.Change(ObjectKind.Stair, [stair], "steps", "12"));
        Assert.That(Facts(stair).Note, Is.Null, "the rule is off");
    }

    [Test]
    public void StylesAreMadeRenamedAndDeleted()
    {
        Guid stair = TwoFlights();
        OneAction(() => InWindow((w, _) =>
        {
            w.New();
            w.Type("slab_thickness", "0.1");
        }));
        string added = StyleNames(ObjectKind.Stair).Single(n => n != StairStyleName);
        OneAction(() => PanelTests.Change(ObjectKind.Stair, [stair], "style", added));
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(added);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a stair has this style");
            w.Select(added, "Thin");
            w.Rename();
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(Setting(stair, "style")!.GetValue<string>(), Is.EqualTo("Thin"));
        OneAction(() => PanelTests.Change(ObjectKind.Stair, [stair], "style", StairStyleName));
        OneAction(() => InWindow((w, _) =>
        {
            w.Select("Thin");
            w.Delete();
        }));
        Assert.That(StyleNames(ObjectKind.Stair), Is.EqualTo(new[] { StairStyleName }));
    }

    [Test]
    public void AMaterialTypedForAPartIsTheMaterialOfThatPartOnTheDrawnStair()
    {
        Guid stair = TwoFlights();
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("material_flights", "Oak");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(StyleNamed(StairStyleName).PartMaterials?.GetValueOrDefault("Flights"), Is.EqualTo("Oak"));
        // Open the window again: the value is still there, and the drawn flights carry the material.
        InWindow((w, _) => Assert.That(StyleNamed(StairStyleName).PartMaterials?.GetValueOrDefault("Flights"), Is.EqualTo("Oak")));
        // A part given a material of its own gets the document's material of that name, as the walls' cells do.
        bool drawn = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(stair)).InstanceDefinition.GetObjects()
            .Any(o => o.Attributes.MaterialSource == ObjectMaterialSource.MaterialFromObject && o.Attributes.MaterialIndex >= 0
                && Doc.Materials[o.Attributes.MaterialIndex].Name == "Curva Lite: Oak"));
        Assert.That(drawn, Is.True, "the flights are drawn in the material typed for them");
    }

    /// <summary>The panel names the flights that are flat, for a stair that is there; a command that draws one does not ask for it.</summary>
    [Test]
    public void AFlightIsMadeFlatInThePanelOfAStraightStair()
    {
        Guid stair = TwoFlights();
        SettingField field = SettingField.Of(ObjectKind.Stair).Single(f => f.Key == "flat_flights");
        Assert.That(OnRhino.Get(() => field.IsUsed(Doc, [Record(stair).Settings()])), Is.True, "a straight stair");
        Assert.That(field.IsOnlyInPanel);
        BoundingBox steps = Box(stair);
        OneAction(() => OnRhino.Do(() => Models.For(Doc).EditAsAction("Flat flight", Edits.Change(ObjectKind.Stair, [stair], "flat_flights", "2"))));
        Assert.That(Box(stair).Max.X, Is.GreaterThan(steps.Max.X + 1), "the first flight takes the steps of the flat one");
        Assert.That(Box(stair).Max.Z, Is.EqualTo(steps.Max.Z).Within(0.25), "the stair rises as high");
        Assert.That(Setting(stair, "flat_flights")!.GetValue<string>(), Is.EqualTo("2"));
        Guid[] before = Ids(ObjectKind.Stair);
        Assert.That(Setting(TwoFlights(), "flat_flights")?.GetValue<string>() ?? "", Is.Empty, "the next stair has steps");
        Assert.That(before, Has.Length.EqualTo(1));
    }

    [Test]
    public void AWaistIsListedOnlyWhenTheStyleHasNoBoards()
    {
        TwoFlights();
        InWindow((w, _) =>
        {
            Assert.That(w.PartList!.Listed, Does.Contain("Waist"), "a slab style has a waist");
            w.Type("boards", "Yes");
            Assert.That(w.PartList.Listed, Does.Not.Contain("Waist"), "boards have no waist");
            Assert.That(w.PartList.Listed, Does.Contain("Boards"));
        });
    }

    [Test]
    public void TheStylesPartsAreATreeAndEachPartShowsItsOwnValues()
    {
        TwoFlights();
        try
        {
            InTree();
        }
        catch (Exception e)
        {
            TestContext.Out.WriteLine($"TREE EXCEPTION {e.GetType().Name}: {e.Message} at {e.StackTrace}");
            throw;
        }
    }

    private void InTree() => InWindow((w, _) =>
        {
            // A style of slab has the waist, and its boards are left out.
            Assert.That(w.PartList!.Listed, Does.Contain("Waist").And.Contain("Landings").And.Contain("Plan").And.Contain("Comfort"));
            Assert.That(w.PartList.Listed, Does.Contain("Boards (left out)"));
            w.PartList.Choose("Landings");
            Assert.That(w.IsShown("material_landings"), Is.True);
            Assert.That(w.IsShown("material_treads"), Is.False, "a part shows only its own values");
            w.PartList.Choose("Waist");
            Assert.That(w.IsShown("material_flights"), Is.True);
            Assert.That(w.IsShown("material_landings"), Is.False);
            // With boards the waist goes and the boards come.
            w.Type("boards", "Yes");
            Assert.That(w.PartList.Listed, Does.Not.Contain("Waist"));
            Assert.That(w.PartList.Listed, Does.Contain("Boards"));
            w.PartList.Choose("Boards");
            Assert.That(w.IsShown("material_treads"), Is.True);
            Assert.That(w.IsShown("tread_thickness"), Is.True);
        });

    [Test]
    public void AStepNumberMeasuredAgainstTheCurrentAnnotationStyle()
    {
        // Measured in the test Rhino: the text height and font of the document's current annotation style, next to the
        // height that a stair's step number has now for a tread of 280 mm.
        TwoFlights();
        (double height, string face) = OnRhino.Get(() => (Doc.DimStyles.Current.TextHeight, Doc.DimStyles.Current.Font?.FaceName ?? "none"));
        TestContext.Out.WriteLine($"ANNOTATION text height {height} in {Doc.ModelUnitSystem}, font {face}");
        TestContext.Out.WriteLine($"STEP NUMBER height now {Math.Min(0.28 * 0.35, 0.1)} m for a 280 mm tread");
    }

    [TestCase("slab_thickness", "0.6")]
    [TestCase("slab_thickness", "0")]
    [TestCase("slab_thickness", "thick")]
    public void AnImpossibleSizeIsRefusedWithAMessage(string key, string typed)
    {
        TwoFlights();
        string before = State();
        InWindow((w, draft) =>
        {
            w.Type(key, typed);
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            TestContext.Out.WriteLine($"{key} {typed}: {draft.Error}");
            Assert.That(draft.Edits, Is.Empty);
        });
        Assert.That(State(), Is.EqualTo(before));
    }

    /// <summary>The steps without the free height under a slab whose bottom is at 3 m - 0.29 m, as an area of the hole.</summary>
    [TestCase("2", 3, TestName = "ASlabGetsAHoleWithTwoMetresFree")]
    [TestCase("1.5", 6, TestName = "ASlabGetsAHoleWithTheFreeHeightThatIsTyped")]
    [TestCase("\"2100 mm\"", 3, TestName = "TheFreeHeightCanHaveAUnit")]
    public void Hole(string typed, int free)
    {
        Guid stair = TwoFlights(), slab = Slab(-2, -2, 6, 4, "_Elevation=3");
        Assert.That(Box(slab).Min.Z, Is.EqualTo(3 - Thick).Within(1e-6));
        double before = Volume(slab);
        Select();
        OneAction(() => Type($"_-SlabSubtractStair _SelID {slab} _SelID {stair} {typed}"));
        double hole = ((9 - free) * Tread) + 1 + (4 * Tread);
        Assert.That(before - Volume(slab), Is.EqualTo(hole * Thick).Within(1e-5));
        Assert.That(Corners(slab)[1].Min(p => p[0]), Is.EqualTo(free * Tread).Within(1e-6));
        double height = typed == "2" ? 2 : typed == "1.5" ? 1.5 : 2.1;
        for (int step = 1; step <= 9; step++)
        {
            bool isFree = (3 - Thick) - (step * Riser) >= height;
            Assert.That(TopAt(slab, (step - 0.5) * Tread, 0) is not null, Is.EqualTo(isFree), $"step {step}");
        }
    }

    [Test]
    public void ASlabThatTheHoleTakesAwayIsNamed()
    {
        Guid stair = TwoFlights(), slab = Slab(5 * Tread, -0.4, 6 * Tread, 0.4, "_Elevation=3");
        Select();
        Type($"_-SlabSubtractStair _SelID {slab} _SelID {stair} 2");
        Assert.That(Ids(ObjectKind.Slab), Is.Empty);
        Assert.That(History, Does.Contain("1 slab was removed, as nothing was left of it."));
    }

    [Test]
    public void TheHoleDoesNotFollowTheStair()
    {
        Guid stair = TwoFlights(), slab = Slab(-2, -2, 6, 4, "_Elevation=3");
        Select();
        Type($"_-SlabSubtractStair _SelID {slab} _SelID {stair} 2");
        double volume = Volume(slab);
        Select(stair);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertVolume(slab, volume);
    }

    [Test]
    public void TheFreeHeightHasToBeTyped()
    {
        Guid stair = TwoFlights(), slab = Slab(-2, -2, 6, 4, "_Elevation=3");
        string before = State();
        Select();
        Type($"_-SlabSubtractStair _SelID {slab} _SelID {stair} _Enter");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void AHoleThatMakesNoSenseIsRefusedWithAMessage()
    {
        Guid stair = TwoFlights(), low = Slab(-2, -2, 6, 4), aside = Slab(20, 0, 26, 4, "_Elevation=3");
        string before = State();
        foreach ((Guid slab, string typed, string said) in new[]
        {
            (low, "2", "The slab is not above the stair."), (aside, "2", "The stair does not overlap the slab."),
            (aside, "high _Enter", "is not a height"),
        })
        {
            Select();
            Type($"_-SlabSubtractStair _SelID {slab} _SelID {stair} {typed}");
            Assert.That(History, Does.Contain(said));
            AssertRight();
            Assert.That(State(), Is.EqualTo(before));
        }
    }
}
