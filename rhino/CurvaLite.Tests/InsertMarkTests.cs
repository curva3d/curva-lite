using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The mark at the insertion point of a column in plan: none, a triangle, axes or a circle.</summary>
public sealed class InsertMarkTests : MembersTest
{
    [Test]
    public void AColumnStartsWithoutAMarkAndTheSettingIsInItsPanelButNotInThatOfABeam()
    {
        Assert.That(SettingField.Starting(ObjectKind.Column)["insert_mark"]!.GetValue<string>(), Is.EqualTo("none"));
        Assert.That(SettingField.Of(ObjectKind.Column).Select(f => f.Key), Does.Contain("insert_mark"));
        Assert.That(SettingField.Of(ObjectKind.Beam).Select(f => f.Key), Does.Not.Contain("insert_mark"));
        Guid column = Column(1, 2);
        Assert.That(Setting(column, "insert_mark")!.GetValue<string>(), Is.EqualTo("none"));
    }

    [TestCase("Triangle", "triangle")]
    [TestCase("Axes", "axes")]
    [TestCase("Circle", "circle")]
    [TestCase("None", "none")]
    public void TheMarkIsChangedInOneStepAndKeptWhenTheColumnMoves(string label, string kept)
    {
        Guid column = Column(1, 2);
        OneAction(() => PanelTests.Change(ObjectKind.Column, [column], "insert_mark", label));
        Assert.That(Setting(column, "insert_mark")!.GetValue<string>(), Is.EqualTo(kept));
        Select(column);
        OneAction(() => Type("_Move 0,0,0 1,0,0"));
        Assert.That(Setting(column, "insert_mark")!.GetValue<string>(), Is.EqualTo(kept));
        AssertRight();
    }
}
