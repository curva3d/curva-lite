using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The tag styles, their window, and the frames.</summary>
public sealed class TagStyleTests : TagsTest
{
    [Test]
    public void AFileStartsWithAStyleForDoorsAndWindows()
    {
        Assert.That(StyleNames(ObjectKind.Tag), Is.EqualTo(new[] { Starting }));
        Type("_-TagStyles");
        Assert.That(History, Does.Contain("%<tag>%"));
    }

    [Test]
    public void EveryValueOfAStyleCanBeChangedInItsWindow()
    {
        (_, Guid door, Guid tag) = TaggedDoor();
        PanelTests.Change(ObjectKind.Door, [door], "width", "0.8");
        OneAction(() => InWindow((w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Tag styles"));
            foreach ((string key, string typed) in new[] { ("text", "%<tag>%\\n%<width>%"), ("text_height", "30 cm"), ("frame", "hexagon") })
            {
                w.Type(key, typed);
                Assert.That(draft.Error, Is.Null, key);
            }
        }));
        Assert.That(TagStyleNamed(Starting), Is.EqualTo(new TagStyle(Starting, "%<tag>%\\n%<width>%", 0.3, "hexagon")));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3", "0.8" }));
        Assert.That(PartsOf(tag, "Frame"), Has.Length.EqualTo(1));
    }

    [TestCase("none", 0)]
    [TestCase("rounded", 1)]
    [TestCase("rectangle", 1)]
    [TestCase("hexagon", 1)]
    public void TheFrameGoesAroundTheText(string frame, int count)
    {
        Guid tag = Tag(Wall(0, 0, 6, 0));
        Edit(Edits.ChangeStyle(Starting, TagStyleNamed(Starting) with { Frame = frame }, ObjectKind.Tag));
        foreach (string text in new[] { "I", "D3", "North wall of the hall", "Two\\nlines", "%<description>%" })
        {
            SetTag(tag, "text", text);
            AssertRight();
            bool isEmpty = text.StartsWith('%');
            GeometryBase[] around = PartsOf(tag, "Frame"), letters = PartsOf(tag, "Text");
            Assert.That(around, Has.Length.EqualTo(count));
            Assert.That(letters.Length == 0, Is.EqualTo(isEmpty), text);
            if (count == 0)
            {
                Assert.That(PartsOf(tag, "Place"), Has.Length.EqualTo(isEmpty ? 1 : 0), "something to select");
                continue;
            }
            Curve edge = (Curve)around[0];
            Assert.That(edge.IsClosed && edge.IsPlanar());
            foreach (Point3d p in letters.Cast<Hatch>().SelectMany(h => h.Get3dCurves(true)).SelectMany(c => c.DivideByCount(20, true).Select(c.PointAt)))
            {
                Assert.That(edge.Contains(p, new Plane(p, Vector3d.ZAxis), 1e-4), Is.EqualTo(PointContainment.Inside), $"{text} at {p}");
            }
        }
    }

    [Test]
    public void StylesAreMadeRenamedAndDeleted()
    {
        (_, _, Guid tag) = TaggedDoor();
        OneAction(() => InWindow((w, _) => w.New()));
        string added = StyleNames(ObjectKind.Tag).Single(n => n != Starting);
        OneAction(() => SetTag(tag, "style", added));
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(added);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a tag has this style");
            w.Select(added, "Wall tag");
            w.Rename();
        }));
        Assert.That(Setting(tag, "style")!.GetValue<string>(), Is.EqualTo("Wall tag"));
    }

    [Test]
    public void AnImpossibleValueIsRefusedWithAMessage() => InWindow((w, draft) =>
    {
        w.Type("text_height", "0");
        Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
        Assert.That(draft.Edits, Is.Empty);
    });
}
