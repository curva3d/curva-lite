using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Steel sections by name in the style windows of columns and beams, as docs/behaviour/34 says.</summary>
public sealed class SteelSectionTests : MembersTest
{
    [Test]
    public void ASectionByNameFillsInTheSizesAndTypingASizeLeavesTheName()
    {
        string[] before = StyleNames(ObjectKind.Beam);
        OneAction(() => InWindow(ObjectKind.Beam, (w, _) =>
        {
            w.New();
            w.ChooseSection("IPE 300");
            Profile p = w.Chosen!.Profile;
            Assert.That(p.Kind, Is.EqualTo("i_section"));
            Assert.That(new[] { p.Width, p.Depth, p.WebThickness, p.FlangeThickness }, Is.EqualTo(new[] { 0.15, 0.3, 0.0071, 0.0107 }).Within(1e-9));
            Assert.That(w.Chosen.Section, Is.EqualTo("IPE 300"));
            w.ChooseSection("RHS 100 x 50 x 4");
            Assert.That(w.Chosen!.Profile.Kind, Is.EqualTo("rect_hollow"));
            w.ChooseSection("IPE 300");
            w.Type("width", "0.2");
            Assert.That(w.Chosen!.Section, Is.Null, "the sizes are not those of the section any more");
            w.ChooseSection("IPE 300");
        }));
        string added = StyleNames(ObjectKind.Beam).Except(before).Single();
        Guid beam = Beam("0,0,3", "4,0,3", $"_Style={added.Replace(' ', '_')}");
        // OPO has no rounded corners inside the section, so the area is that of its plates: 2 b tf + (h - 2 tf) tw.
        AssertVolume(beam, ((2 * 0.15 * 0.0107) + ((0.3 - (2 * 0.0107)) * 0.0071)) * 4);
    }

    [Test]
    public void EachNamedSizeHasASectionOfItsOwn() => InWindow(ObjectKind.Beam, (w, _) =>
    {
        w.New();
        w.ChooseSection("IPE 300");
        w.AddSize();
        w.ChooseSection("IPE 200");
        Assert.That(w.Chosen!.AllSizes.Select(s => s.Section), Is.EqualTo(new[] { "IPE 300", "IPE 200" }));
        Assert.That((w.Chosen.Section, w.Chosen.Profile.Depth), Is.EqualTo(("IPE 300", 0.3)), "the first size is that of the style");
        w.ChooseSection("RHS 100 x 50 x 4");
        Assert.That(w.Chosen!.AllSizes.Select(s => s.Section), Is.EqualTo(new[] { null, "RHS 100 x 50 x 4" }), "all sizes have the same kind of profile");
    });

    [Test]
    public void AColumnIsOfferedNoAngle()
    {
        InWindow(ObjectKind.Column, (_, draft) =>
        {
            Assert.That(draft.Sections.Select(s => s.Family), Does.Contain("IPE").And.Contain("CHS").And.Not.Contain("IS Angle"));
        });
        InWindow(ObjectKind.Beam, (_, draft) => Assert.That(draft.Sections.Select(s => s.Family), Does.Contain("IS Angle")));
    }
}
