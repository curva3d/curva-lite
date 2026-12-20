using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Slabs in pieces, adding and subtracting on several slabs, and the own thickness of a layer.</summary>
public sealed class SlabPieceTests : SlabsTest
{
    /// <summary>A slab of 6 by 4 m with a strip of 1 m taken out of its middle.</summary>
    private Guid InTwo()
    {
        Guid slab = Slab(0, 0, 6, 4), strip = Square(2, -1, 3, 5);
        Area("SlabSubtract", slab, strip);
        AssertRight();
        OnRhino.Do(() => Doc.Objects.Delete(strip, true));
        return slab;
    }

    private void Change(string command, Guid[] slabs, params Guid[] curves)
    {
        Select();
        Type($"_-{command} {string.Join(" ", slabs.Select(s => $"_SelID {s}"))} _Enter {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter");
    }

    [Test]
    public void ASlabInTwoPiecesStaysOneObject()
    {
        Guid slab = Slab(0, 0, 6, 4), strip = Square(2, -1, 3, 5);
        OneAction(() => Area("SlabSubtract", slab, strip));
        Assert.That(Ids(ObjectKind.Slab), Is.EqualTo(new[] { slab }));
        AssertVolume(slab, 20 * Thick);
        Assert.That(LayerLines(slab), Has.Length.EqualTo(4), "two lines around each piece");
        Assert.That(PanelTests.Shown(ObjectKind.Slab, [slab], "area"), Is.EqualTo("20 m²"));
        Select(slab);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc)).Select(h => h.Name), Is.EqualTo(new[]
        {
            "Corner1", "Corner2", "Corner3", "Corner4", "Piece2Corner1", "Piece2Corner2", "Piece2Corner3", "Piece2Corner4",
        }));
        OneAction(() => Type("_Move 0,0 10,0"));
        AssertVolume(slab, 20 * Thick);
        AssertBox(slab, new(10, 0, -Thick), new(16, 4, 0));
        OneAction(() => PanelTests.Change(ObjectKind.Slab, [slab], "style", Concrete));
        AssertVolume(slab, 20 * 0.2);
    }

    [Test]
    public void ACornerOfTheSecondPieceCanBeDragged()
    {
        Guid slab = InTwo();
        Select(slab);
        Handle far = OnRhino.Get(() => Handles.Shown(Doc)).Single(h => h.Place.DistanceTo(new Point3d(6, 4, 0)) < 1e-6);
        Assert.That(far.Name, Does.StartWith("Piece2"));
        OneAction(() => Type($"_MoveObjectPoint _{far.Name} 8,4"));
        AssertVolume(slab, (20 + 4) * Thick);
    }

    [Test]
    public void ItStaysInTwoPiecesAfterSavingAndOpening()
    {
        Guid slab = InTwo();
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Layer", Edits.SetSlabLayer([slab], 0, 0.1)));
        string file = File("slab-pieces.3dm");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        AssertVolume(slab, 20 * (Thick + 0.04));
        Guid between = Square(2, 0, 3, 4);
        OneAction(() => Area("SlabAdd", slab, between));
        AssertVolume(slab, 24 * (Thick + 0.04));
    }

    [Test]
    public void SeveralSlabsTakeSeveralCurvesAtAnyHeight()
    {
        Guid[] slabs = [Slab(0, 0, 4, 4), Slab(6, 0, 10, 4)];
        Guid across = Square(3, 1, 7, 2, 12);
        // Seen from above this is a square of 1 by 1 m.
        Guid sloped = Closed(new(1, 1, 5), new(2, 1, 6), new(2, 2, 6), new(1, 2, 5));
        OneAction(() => Change("SlabSubtract", slabs, across, sloped));
        AssertVolume(slabs[0], (16 - 1 - 1) * Thick);
        AssertVolume(slabs[1], (16 - 1) * Thick);
        OneAction(() => Change("SlabAdd", slabs, across));
        AssertVolume(slabs[0], (16 - 1 + 3) * Thick);
        AssertVolume(slabs[1], (16 + 3) * Thick);
    }

    [Test]
    public void ASlabWithNothingLeftIsRemovedWithItsTagAndAMessage()
    {
        Guid slab = Slab(0, 0, 4, 4), other = Slab(6, 0, 10, 4);
        Guid all = Square(-1, -1, 5, 5);
        OneAction(() => Change("SlabSubtract", [slab, other], all));
        Assert.That(Ids(ObjectKind.Slab), Is.EqualTo(new[] { other }));
        Type("_Undo");
        Change("SlabSubtract", [slab, other], all);
        Assert.That(History, Does.Contain("1 slab was removed, as nothing was left of it."));
        Type("_Undo");
        Change("SlabSubtract", [slab, other], Square(-1, -1, 11, 5));
        Assert.That(History, Does.Contain("2 slabs were removed, as nothing was left of them."));
        Assert.That(Ids(ObjectKind.Slab), Is.Empty);
    }

    [TestCase("SlabAdd")]
    [TestCase("SlabSubtract")]
    public void ACurveThatTouchesNoSlabChangesNothingAndIsNamed(string command)
    {
        Guid slab = Slab(0, 0, 4, 4), away = Square(20, 0, 21, 1);
        string before = State();
        Change(command, [slab], away);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("1 curve does not touch a slab, so it changed nothing."));
        Change(command, [slab], away, Square(3, 3, 5, 5));
        Assert.That(History, Does.Contain("1 curve does not touch a slab, so it changed nothing."));
        AssertVolume(slab, (command == "SlabAdd" ? 19 : 15) * Thick);
        Assert.That(Corners(slab), Has.Length.EqualTo(1), "the loose curve made no second piece");
    }

    [Test]
    public void CurvesWithoutAnOutlineFromAboveAreSkipped()
    {
        Guid slab = Slab(0, 0, 4, 4);
        Guid upright = Closed(new(1, 1, 0), new(2, 1, 0), new(2, 1, 1), new(1, 1, 1));
        Guid bent = Closed(new(1, 1, 0), new(2, 1, 1), new(2, 2, 0), new(1, 2, 1));
        Guid open = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 9, 0), new Point3d(4, 9, 0)));
        string before = State();
        Change("SlabSubtract", [slab], upright, bent, open);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("1 curve that is upright").And.Contain("1 curve that is not flat").And.Contain("1 curve that is not closed"));
    }

    [Test]
    public void SlabsAndCurvesThatAreSelectedAlreadyAreUsedAtOnce()
    {
        Guid[] slabs = [Slab(0, 0, 4, 4), Slab(6, 0, 10, 4)];
        Guid curve = Square(3, 1, 7, 2, 3);
        Select([.. slabs, curve]);
        OneAction(() => Type("_-SlabSubtract"));
        AssertVolume(slabs[0], 15 * Thick);
        AssertVolume(slabs[1], 15 * Thick);
    }

    [Test]
    public void OneSlabCanHaveItsOwnThicknessOfALayer()
    {
        Guid[] slabs = [Slab(0, 0, 4, 4), Slab(6, 0, 10, 4)];
        Assert.That(Layers(slabs[0]), Is.EqualTo(new[] { "(0.06 m)", "(0.03 m)", "(0.2 m)" }));
        OneAction(() => SetLayer([slabs[0]], 2, "250 mm"));
        Assert.That(Layers(slabs[0]), Is.EqualTo(new[] { "(0.06 m)", "(0.03 m)", "0.25 m" }));
        AssertVolume(slabs[0], 16 * (Thick + 0.05));
        AssertVolume(slabs[1], 16 * Thick);
        Assert.That(Layers(slabs)[2], Is.EqualTo("(Varies)"));
        Assert.That(PanelTests.Shown(ObjectKind.Slab, [slabs[0]], "thickness"), Does.StartWith("0.34"));
        // For both at once, and then that of the style again.
        OneAction(() => SetLayer(slabs, 2, "0.1"));
        Assert.That(slabs.Select(Volume), Is.All.EqualTo(16 * (Thick - 0.1)).Within(1e-5));
        OneAction(() => SetLayer(slabs, 2, ""));
        Assert.That(slabs.Select(Volume), Is.All.EqualTo(16 * Thick).Within(1e-5));
    }

    /// <summary>The box is empty already when the slabs differ, so there the key says what is meant.</summary>
    [Test]
    public void SlabsThatDifferGetTheThicknessOfTheStyleAgain()
    {
        Guid[] slabs = [Slab(0, 0, 4, 4), Slab(6, 0, 10, 4)];
        SetLayer([slabs[0]], 2, "0.25");
        Assert.That(Layers(slabs)[2], Is.EqualTo("(Varies)"));
        string before = State();
        SetLayer(slabs, 2, "");
        Assert.That(State(), Is.EqualTo(before), "leaving the box changes nothing");
        OneAction(() => SetLayer(slabs, 2, "", true));
        Assert.That(Layers(slabs)[2], Is.EqualTo("(0.2 m)"));
        Assert.That(slabs.Select(Volume), Is.All.EqualTo(16 * Thick).Within(1e-5));
    }

    [Test]
    public void ABadCurveIsSkippedAndTheOthersAreUsed()
    {
        Guid slab = Slab(0, 0, 6, 4), good = Square(3, 1, 4, 2);
        Guid tiny = Square(1, 1, 1.005, 1.005);
        Change("SlabSubtract", [slab], good, tiny);
        AssertVolume(slab, 23 * Thick);
        Assert.That(History, Does.Contain("1 curve was skipped. The curve is too small."));
    }

    [TestCase("thick")]
    [TestCase("-1")]
    [TestCase("0")]
    public void AThicknessThatCannotBeChangesNothing(string typed)
    {
        Guid slab = Slab(0, 0, 4, 4);
        string before = State();
        SetLayer([slab], 0, typed);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(Layers(slab)[0], Is.EqualTo("(0.06 m)"));
    }

    [Test]
    public void TheLayersHideForSlabsOfDifferentStyles()
    {
        Guid[] slabs = [Slab(0, 0, 4, 4), Slab(6, 0, 10, 4, "_Style=\"Concrete_200_mm\"")];
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Slab);
            page.Show(Doc, slabs);
            Assert.That(page.HasLayers, Is.False);
            page.Show(Doc, [slabs[1]]);
            Assert.That(page.HasLayers, Is.True);
            Assert.That(page.Layers!.Boxes, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void ASlabStartsAsLoadBearingAndThatCanBeChanged()
    {
        Guid slab = Slab(0, 0, 4, 4);
        Assert.That(Setting(slab, "load_bearing")!.GetValue<bool>(), Is.True);
        OneAction(() => PanelTests.Change(ObjectKind.Slab, [slab], "load_bearing", "No"));
        Assert.That(Setting(slab, "load_bearing")!.GetValue<bool>(), Is.False);
        Assert.That(Setting(Slab(6, 0, 9, 4, "_LoadBearing=_No"), "load_bearing")!.GetValue<bool>(), Is.False);
    }

    private static void SetLayer(Guid[] slabs, int layer, string typed, bool isMeant = false) => OnRhino.Do(() =>
    {
        SettingsPage page = new(ObjectKind.Slab);
        page.Show(Doc, slabs);
        page.Layers!.Boxes[layer].Text = typed;
        page.Layers.Commit(layer, isMeant);
    });

    /// <summary>What each box says, with what it says in grey in brackets.</summary>
    private static string[] Layers(params Guid[] slabs) => OnRhino.Get(() =>
    {
        SettingsPage page = new(ObjectKind.Slab);
        page.Show(Doc, slabs);
        return page.Layers!.Boxes.Select((TextBox b) => b.Text.Length > 0 ? b.Text : $"({b.PlaceholderText})").ToArray();
    });
}
