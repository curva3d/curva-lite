using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Several named sizes in a style of columns or beams.</summary>
public sealed class MemberSizeTests : MembersTest
{
    private static void Steel() => Edit(Edits.AddStyle(
        new ProfileStyle("beam", "Steel", new Profile("i_section", 0.1, 0.2, 0.01, 0.02, 0.01), "steel", null)
        {
            Sizes = [new("Small", 0.1, 0.2, 0.01, 0.02, 0.01), new("Large", 0.2, 0.5, 0.01, 0.02, 0.01)],
        },
        ObjectKind.Beam));

    private static string? Named(Guid id) => Record(id).Settings()["profile"]?.GetValue<string>();

    private static double Deep(Guid id) => OnRhino.Get(() =>
    {
        Rhino.Geometry.BoundingBox box = Doc.Objects.FindId(id).Geometry.GetBoundingBox(true);
        return Math.Round(box.Max.Z - box.Min.Z, 6);
    });

    [Test]
    public void ABeamIsPlacedWithAChosenSize()
    {
        Steel();
        Guid first = Beam("0,0,3", "4,0,3", "_Style=Steel");
        Guid large = Beam("0,2,3", "4,2,3", "_Style=Steel _Profile=Large");
        Guid own = Beam("0,4,3", "4,4,3", "_Style=Steel _Profile=Large _Depth=0.6");
        Assert.That(new[] { Named(first), Named(large), Named(own) }, Is.EqualTo(new[] { "Small", "Large", null }));
        Assert.That(new[] { Deep(first), Deep(large), Deep(own) }, Is.EqualTo(new[] { 0.2, 0.5, 0.6 }));
    }

    [Test]
    public void TheWindowAddsChangesAndDeletesASize()
    {
        Guid beam = Beam("0,0,3", "4,0,3");
        InWindow(ObjectKind.Beam, (window, _) =>
        {
            Assert.That(window.SizeNames, Is.EqualTo(new[] { "Default" }));
            window.DeleteSize();
            Assert.That(window.SizeNames, Is.EqualTo(new[] { "Default" }), "the last one stays");
            window.AddSize();
            window.Type("size_name", "Deep");
            window.Type("depth", "0.8");
            Assert.That(window.SizeNames, Is.EqualTo(new[] { "Default", "Deep" }));
        });
        Assert.That((Named(beam), Deep(beam)), Is.EqualTo(("Default", 0.5)), "its size did not change");
        Change(beam, "profile", "Deep");
        Assert.That(Deep(beam), Is.EqualTo(0.8));
        OneAction(() => InWindow(ObjectKind.Beam, (window, _) =>
        {
            window.SelectSize(1);
            window.Type("depth", "0.9");
        }));
        Assert.That(Deep(beam), Is.EqualTo(0.9), "it follows its size");
        InWindow(ObjectKind.Beam, (window, _) =>
        {
            window.SelectSize(1);
            window.DeleteSize();
        });
        Assert.That((Named(beam), Deep(beam)), Is.EqualTo(((string?)null, 0.9)), "it keeps its numbers");
        Type("_Undo");
        Assert.That((Named(beam), Deep(beam)), Is.EqualTo(("Deep", 0.9)));
    }

    [Test]
    public void ThePanelShowsTheSizeAndOther()
    {
        Steel();
        Guid beam = Beam("0,0,3", "4,0,3", "_Style=Steel _Profile=Large");
        OnRhino.Do(() =>
        {
            using SettingsControl panel = new(SettingField.Of(ObjectKind.Beam));
            void Show() => panel.Show(Doc, [SettingField.WithSizes(ObjectKind.Beam, Record(beam).Settings(), null, Doc)]);
            (SettingField Field, JsonNode? Value)? changed = null;
            panel.Changed += (field, value) => changed = (field, value);
            Show();
            DropDown list = (DropDown)panel.Control("profile");
            Assert.That(list.SelectedValue?.ToString(), Is.EqualTo("Large"));
            Assert.That(((TextBox)panel.Control("depth")).PlaceholderText, Does.Contain("5"), "the depth of the size");
            Assert.That((panel.Control("web_thickness").Visible, panel.Control("wall_thickness").Visible), Is.EqualTo((true, false)));
            list.SelectedIndex = list.Items.ToList().FindIndex(i => i.Text == MemberSizes.Other);
            Assert.That(changed?.Field.Key, Is.EqualTo("profile"));
            Assert.That(changed?.Value, Is.Null);
        });
        Change(beam, "profile", null);
        Assert.That((Named(beam), Deep(beam)), Is.EqualTo(((string?)null, 0.5)));
        Assert.That(Record(beam).Settings()["depth"]!.GetValue<double>(), Is.EqualTo(0.5).Within(1e-9));
    }
}
