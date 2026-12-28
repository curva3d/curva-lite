using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Making tags, what they show, and how they go along with their objects.</summary>
public sealed class TagTests : TagsTest
{
    private static void AssertAt(Guid tag, Point3d place) => Assert.That(At(tag).DistanceTo(place), Is.LessThan(1e-6), $"{At(tag)}, not {place}");

    private static bool AreApart(BoundingBox a, BoundingBox b) =>
        a.Max.Y < b.Min.Y + 1e-6 || a.Min.Y > b.Max.Y - 1e-6 || a.Max.X < b.Min.X + 1e-6 || a.Min.X > b.Max.X - 1e-6;

    [Test]
    public void SelectedObjectsEachGetATagBesideThem()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid[] doors = [Door(1, 0), Door(4, 0)];
        Array.ForEach(doors, d => Mark(d, "D3"));
        Select(doors);
        OneAction(() => Type("_-Tag _Enter"));
        Guid[] tags = Ids(ObjectKind.Tag);
        Assert.That(tags.Select(t => Record(t).Host()), Is.EquivalentTo(doors));
        Assert.That(tags.Select(t => Words(t).Single()), Is.All.EqualTo("D3"));
        foreach (Guid tag in tags)
        {
            BoundingBox box = Box(tag);
            Assert.That(box.Max.Y, Is.LessThan(-0.15), "clear of the wall, on the side that the door does not open to");
            Assert.That(box.Center.Y, Is.EqualTo(-0.65).Within(1e-6), "its middle is 500 mm out from the face of the wall, as in VisualARQ");
        }
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(tags[0]).Attributes.LayerIndex].Name), Is.EqualTo("Tags"));
        // Selecting in the command, and a second tag for the same object.
        Select();
        OneAction(() => Type($"_-Tag _SelID {doors[0]} _SelID {wall} _Enter"));
        Assert.That(Ids(ObjectKind.Tag), Has.Length.EqualTo(4));
        Guid second = Ids(ObjectKind.Tag).Except(tags).Single(t => Record(t).Host() == doors[0]);
        Guid first = tags.Single(t => Record(t).Host() == doors[0]);
        Assert.That(AreApart(Box(first), Box(second)), "not on each other");
    }

    [Test]
    public void ANewTagKeepsClearOfTheTagsOfOtherObjects()
    {
        Guid wall = Wall(5, 0, 5, 6);
        Guid door = Make($"_-Door {DoorSize} 5,3 4,3 _Enter", ObjectKind.Door);
        Mark(door, "D2");
        Guid doorTag = Tag(door);
        Edit(Edits.AddStyle(TagStyleNamed(Starting) with { Name = "Long", Text = "%<style.name>%, %<length>% m" }, ObjectKind.Tag));
        Guid wallTag = Tag(wall, "_Style=Long _Orientation=_Aligned_with_object");
        Assert.That(AreApart(Box(doorTag), Box(wallTag)), $"{Box(doorTag)} and {Box(wallTag)}");
        Assert.That(AreApart(Box(wallTag), Box(wall)), "still beside the wall");
        Assert.That(Box(wallTag).Center.Y, Is.InRange(0.0, 6.0), "along the wall");
    }

    [Test]
    public void ATagGoesWhereTheUserClicks()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid door = Door(3, 0);
        Select();
        OneAction(() => Type($"_-Tag _Point _SelID {door} 5,-2 _SelID {wall} 1,-2 _Enter"));
        Guid[] tags = Ids(ObjectKind.Tag);
        AssertAt(tags.Single(t => Record(t).Host() == door), new(5, -2, 0));
        AssertAt(tags.Single(t => Record(t).Host() == wall), new(1, -2, 0));
    }

    [Test]
    public void TheSettingsCanBeTypedInTheCommand()
    {
        Guid wall = Wall(0, 0, 0, 6);
        Guid tag = Tag(wall, "_Orientation=_Aligned_with_object _FixedPosition=_Yes");
        Assert.That(Setting(tag, "fixed_position")!.GetValue<bool>());
        Assert.That(Math.Abs(Known(tag).Frame.XAxis[1]), Is.EqualTo(1).Within(1e-9), "along the wall");
        Assert.That(AreApart(Box(tag), Box(wall)), "beside the wall");
    }

    [Test]
    public void ATagFollowsItsObjectAndAFixedOneStays()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Point3d old = At(tag);
        Select(wall);
        OneAction(() => Type("_Move 0,0 1,2"));
        AssertAt(tag, old + new Vector3d(1, 2, 0));
        Select(door);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertAt(tag, old + new Vector3d(2, 2, 0));
        Select(wall);
        OneAction(() => Type("_Rotate 1,2 90"));
        AssertAt(tag, new(1 - old.Y, old.X + 3, old.Z));
        OneAction(() => SetTag(tag, "fixed_position", "Yes"));
        Point3d fixedAt = At(tag);
        Select(wall);
        OneAction(() => Type("_Move 0,0 3,3"));
        AssertAt(tag, fixedAt);
        Select(tag);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertAt(tag, fixedAt + new Vector3d(1, 0, 0));
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void ATagThatIsSelectedTooMovesOnce(bool withWall, bool withDoor)
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Point3d old = At(tag);
        Select([tag, .. withWall ? new[] { wall } : [], .. withDoor ? new[] { door } : []]);
        OneAction(() => Type("_Move 0,0 1,0"));
        AssertAt(tag, old + new Vector3d(1, 0, 0));
    }

    [Test]
    public void ATagGoesWithItsObjectAndComesBack()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Select(door);
        OneAction(() => Type("_Delete"));
        Assert.That(Exists(tag), Is.False);
        Type("_Undo");
        AssertRight();
        Assert.That(Exists(tag) && Exists(door));
        Select(wall);
        OneAction(() => Type("_Delete"));
        Assert.That(Exists(tag) || Exists(door), Is.False, "the door goes with its wall and the tag with the door");
        Type("_Undo");
        AssertRight();
        Select(tag);
        OneAction(() => Type("_Delete"));
        Assert.That(Exists(door), "a tag takes nothing with it");
    }

    [Test]
    public void ACopyBelongsToTheCopyOfItsObject()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Point3d old = At(tag);
        Select(wall, door, tag);
        OneAction(() => Type("_Copy 0,0 0,9 _Enter"));
        Guid door2 = Ids(ObjectKind.Door).Except([door]).Single(), tag2 = Ids(ObjectKind.Tag).Except([tag]).Single();
        Assert.That((Record(tag).Host(), Record(tag2).Host()), Is.EqualTo(((Guid?)door, (Guid?)door2)));
        AssertAt(tag2, old + new Vector3d(0, 9, 0));
        OneAction(() => Mark(door2, "D4"));
        Assert.That((Words(tag)[0], Words(tag2)[0]), Is.EqualTo(("D3", "D4")));
        Select(door2);
        OneAction(() => Type("_Delete"));
        Assert.That((Exists(tag), Exists(tag2)), Is.EqualTo((true, false)));
        // Only the tag: another one for the same door.
        Select(tag);
        OneAction(() => Type("_Copy 0,0 0,-1 _Enter"));
        Assert.That(Ids(ObjectKind.Tag).Select(t => Record(t).Host()), Is.EqualTo(new Guid?[] { door, door }));
    }

    [Test]
    public void AnArrayGivesEachTagItsOwnObject()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        Select(wall, door, tag);
        OneAction(() => Type("_-Array 1 3 1 5 _Enter"));
        Guid[] tags = Ids(ObjectKind.Tag);
        Assert.That(tags, Has.Length.EqualTo(3));
        Assert.That(tags.Select(t => Record(t).Host()), Is.EquivalentTo(Ids(ObjectKind.Door)));
        double apart = Known(door).Frame.Origin[1] - At(tag).Y;
        foreach (Guid one in tags)
        {
            Assert.That(Known(Record(one).Host()!.Value).Frame.Origin[1] - At(one).Y, Is.EqualTo(apart).Within(1e-6), "beside its own door");
        }
    }

    [Test]
    public void ATagShowsTheValuesOfItsObjectAndNothingForWhatItDoesNotHave()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        PanelTests.Change(ObjectKind.Door, [door], "width", "0.8");
        OneAction(() => SetTag(tag, "text", "%<tag>%\\n%<element.width>% x"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3", "0.8 x" }));
        OneAction(() => PanelTests.Change(ObjectKind.Door, [door], "width", "0.9"));
        Assert.That(Words(tag)[1], Is.EqualTo("0.9 x"));
        OneAction(() => SetTag(tag, "text", "[%<length>%%<volume>%%<profile.width>%%<description>%]"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "[]" }));
        OneAction(() => SetTag(tag, "text", "%<length>%"));
        Assert.That(PartsOf(tag, "Frame"), Has.Length.EqualTo(1), "the empty frame stays to select");
        OneAction(() => SetTag(tag, "text", ""));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }), "the text of the style again");
        Assert.That(PanelTests.Shown(ObjectKind.Tag, [tag], "text"), Is.EqualTo("%<tag>%"));
        Guid ofWall = Tag(wall);
        OneAction(() => SetTag(ofWall, "text", "%<length>%"));
        Assert.That(Words(ofWall), Is.EqualTo(new[] { "6" }));
    }

    [Test]
    public void EveryKindOfObjectCanHaveATag()
    {
        Walls(0, 0, 6, 4);
        Door(3, 0);
        Opening(1, 0);
        Make($"_-Window {WindowSize} 5,0 5,1 _Enter", ObjectKind.Window);
        Column(10, 0);
        Beam("10,5,3", "14,5,3");
        Make("_-FloorSlab 20,0 24,3 _Enter", ObjectKind.Slab);
        Make("_-Stair 30,0 35,0 _Enter _Enter", ObjectKind.Stair);
        Make("_-Roof 80,0 84,3 _Enter", ObjectKind.Roof);
        Make("_-Railing 40,0 44,0 _Enter _Enter", ObjectKind.Railing);
        Make("_-CurtainWall 50,0 54,0 _Enter _Enter", ObjectKind.CurtainWall);
        // Furniture, elements and annotations come from a block, which the first command takes for the style.
        OnRhino.Do(() =>
        {
            Box box = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 0.9));
            Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin, [box.ToBrep()]);
        });
        Make("_-Furniture Chair 60,0 _Enter _Enter", ObjectKind.Furniture);
        Make("_-Element Chair 64,0 _Enter _Enter", ObjectKind.Element);
        Make("_-Annotation Chair 68,0 _Enter _Enter", ObjectKind.Annotation);
        Space(2, 2);
        Line(-1, 2, 7, 2, 7, 5, "A");
        Edit(Edits.AddStyle(TagStyleNamed(Starting) with { Name = "With name", Text = "%<style.name>%|" }, ObjectKind.Tag));
        // A table has no block to tag, and a guide has a label of its own.
        foreach (ObjectKind kind in Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.Tag or ObjectKind.Table or ObjectKind.Guide or ObjectKind.OpeningElevation or ObjectKind.OwnProfile)))
        {
            Guid element = Ids(kind)[0];
            Select();
            Guid tag = Tag(element, "_Style=With_name");
            Assert.That(Words(tag).Single(), Does.EndWith("|"), $"{kind}");
            if (kind == ObjectKind.Stair)
            {
                Assert.That(Box(tag).Center.X, Is.EqualTo(29.5).Within(1e-6), "its middle is 500 mm before the stair, as in VisualARQ, so a long text reaches it");
            }
            else if (kind == ObjectKind.Railing)
            {
                Assert.That(Box(tag).Center.X, Is.EqualTo(40).Within(1e-6), "at the first point of the railing, as in VisualARQ");
            }
            else if (kind is not (ObjectKind.Space or ObjectKind.Section))
            {
                Assert.That(AreApart(Box(tag), Box(element)), $"the tag of a {kind} lies on it: {Box(tag)} and {Box(element)}");
            }
        }
    }

    [Test]
    public void ThePanelShowsAndMovesItsPosition()
    {
        (_, _, Guid tag) = TaggedDoor();
        OneAction(() => SetTag(tag, "position", "5, -2.5, 0"));
        AssertAt(tag, new(5, -2.5, 0));
        Assert.That(PanelTests.Shown(ObjectKind.Tag, [tag], "position"), Is.EqualTo("5, -2.5, 0"));
        OneAction(() => SetTag(tag, "position", "500 cm, 1, 0"));
        AssertAt(tag, new(5, 1, 0));
        string before = State();
        SetTag(tag, "position", "5, 1");
        SetTag(tag, "position", "a, b, c");
        Assert.That(State(), Is.EqualTo(before));
        OneAction(() => SetTag(tag, "orientation", "Vertical"));
        Assert.That(Math.Abs(Known(tag).Frame.XAxis[1]), Is.EqualTo(1).Within(1e-9));
        OneAction(() => SetTag(tag, "name", "Own"));
        OneAction(() => SetTag(tag, "description", "Wide"));
    }

    [Test]
    public void ItStaysFlatAndItsPreviewFollowsItsObject()
    {
        (Guid wall, Guid door, Guid tag) = TaggedDoor();
        string before = State();
        Select(tag);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(HandleNames(tag), Is.Empty, "no control points");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            preview.Show(Edits.Transform([door], new System.Text.Json.Nodes.JsonObject { ["kind"] = "move", ["by"] = Edits.Numbers(1, 0, 0) }));
            Assert.That(preview.Last!.Objects.Select(o => o.Id), Does.Contain(tag));
            preview.Show(TagEdits.Add(Guid.NewGuid(), wall, null, LevelStore.Of(Doc).List, SettingField.Starting(ObjectKind.Tag)));
            Assert.That(preview.Last!.Objects, Is.Not.Empty);
        });
        Assert.That(State(), Is.EqualTo(before));
    }
}
