using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Settings typed in one piece on the command line, as Option=Value, the way Rhino's own commands read them.</summary>
public sealed class TypedOptionTests : SlabsTest
{
    [TestCase("_Alignment=_Left", "alignment", "left")]
    [TestCase("_Alignment=Right", "alignment", "right")]
    [TestCase("Alignment=left", "alignment", "left")]
    [TestCase("_Style=Partition_100_mm", "style", "Partition 100 mm")]
    [TestCase("_Style=_partition_100_mm", "style", "Partition 100 mm")]
    [TestCase("_Name=North", "name", "North")]
    [TestCase("_Name=\"North side\"", "name", "North side")]
    public void AWallReadsTexts(string option, string key, string value) =>
        Assert.That(Setting(Drawn(option), key)!.GetValue<string>(), Is.EqualTo(value));

    [TestCase("_Height=3", "height", 3)]
    [TestCase("_Height=3.1_m", "height", 3.1)]
    [TestCase("_Height=310_cm", "height", 3.1)]
    [TestCase("_AlignmentOffset=0.2", "alignment_offset", 0.2)]
    [TestCase("_Elevation=-0.5", "elevation", -0.5)]
    public void AWallReadsLengths(string option, string key, double value) =>
        Assert.That(Setting(Drawn(option), key)!.GetValue<double>(), Is.EqualTo(value).Within(1e-9));

    [TestCase("_LoadBearing=_Yes", true)]
    [TestCase("_LoadBearing=No", false)]
    public void AWallReadsYesAndNo(string option, bool value) =>
        Assert.That(Setting(Drawn(option), "load_bearing")!.GetValue<bool>(), Is.EqualTo(value));

    [Test]
    public void AnAutomaticHeightCanBeTyped() => Assert.That(Setting(Drawn("_Height=3 _Height=_Automatic"), "height"), Is.Null);

    [Test]
    public void SeveralOptionsWorkTogetherAndBetweenPoints()
    {
        Guid wall = Make("_-Wall _Height=3 _Alignment=_Left 0,0 _LoadBearing=_Yes 4,0 _Enter _Enter", ObjectKind.Wall);
        Assert.That(Setting(wall, "height")!.GetValue<double>(), Is.EqualTo(3));
        Assert.That(Setting(wall, "alignment")!.GetValue<string>(), Is.EqualTo("left"));
        Assert.That(Setting(wall, "load_bearing")!.GetValue<bool>(), Is.True);
    }

    [TestCase("_Alignment=Sideways", "Sideways")]
    [TestCase("_Height=tall", "tall")]
    [TestCase("_LoadBearing=Perhaps", "Perhaps")]
    [TestCase("_Style=Straw", "Straw")]
    public void AValueThatCannotBeReadChangesNothingAndIsNamed(string option, string named)
    {
        string plain = Record(Wall(0, 5, 4, 5)).Settings().ToJsonString();
        Guid wall = Drawn(option);
        Assert.That(History, Does.Contain($"“{named}” is not a value for"));
        Assert.That(Record(wall).Settings().ToJsonString(), Is.EqualTo(plain));
    }

    [Test]
    public void AnOptionWithoutAValueStillAsks() =>
        Assert.That(Setting(Drawn("_Alignment _Left"), "alignment")!.GetValue<string>(), Is.EqualTo("left"));

    /// <summary>This one left the command waiting, and Rhino crashed in the next test.</summary>
    [TestCase("_End", "end")]
    [TestCase("_Start", "start")]
    public void ADoorReadsItsHinge(string typed, string hinge)
    {
        Wall(0, 0, 4, 0);
        Guid door = Make($"_-Door _Hinge={typed} _Width=0.8 _Aperture=25% 2,0 2,1 _Enter", ObjectKind.Door);
        Assert.That(Setting(door, "hinge")!.GetValue<string>(), Is.EqualTo(hinge));
        Assert.That(Setting(door, "width")!.GetValue<double>(), Is.EqualTo(0.8).Within(1e-9));
        Assert.That(Setting(door, "aperture")!.GetValue<double>(), Is.EqualTo(25));
    }

    [Test]
    public void AnOpeningReadsItsWidth()
    {
        Wall(0, 0, 4, 0);
        Guid opening = Make($"_-Opening {OpeningSize} _Width=1.5 2,0 _Enter", ObjectKind.Opening);
        Assert.That(Setting(opening, "width")!.GetValue<double>(), Is.EqualTo(1.5).Within(1e-9));
    }

    [Test]
    public void ASlabReadsItsAlignment()
    {
        Guid slab = Make("_-FloorSlab _Alignment=_Bottom 0,0 4,3 _Enter", ObjectKind.Slab);
        Assert.That(Setting(slab, "alignment")!.GetValue<string>(), Is.EqualTo("bottom"));
    }

    [TestCase("_Automatic", null)]
    [TestCase("Automatic", null)]
    [TestCase("12", 12)]
    public void AStairReadsItsNumberOfSteps(string typed, int? steps)
    {
        Guid stair = Make($"_-Stair _NumberOfSteps={typed} 0,0 9,0 _Enter", ObjectKind.Stair);
        Assert.That(Setting(stair, "steps")?.GetValue<int>(), Is.EqualTo(steps));
    }

    [Test]
    public void APlanDrawingReadsItsLevel()
    {
        Guid upper = AddLevel(3);
        Wall(0, 0, 4, 0);
        Guid plan = Plan(-1, -1, 5, 1, 12, 0, $"_Level={UI.SettingField.AsOption(LevelName(upper))}");
        Assert.That(DrawingSetting(plan, "level")!.GetValue<string>(), Is.EqualTo(upper.ToString()));
    }

    private Guid Drawn(string options) => Make($"_-Wall {options} 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
}
