using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A tag that is framed by a block of the file, and tags that are made from what is selected.</summary>
public sealed class TagFrameTests : TagsTest
{
    /// <summary>A block with a rectangle that does not lie around its base point, so that the base point shows.</summary>
    private static void Plate(string name, Point3d basePoint, params GeometryBase[] more) => OnRhino.Do(() =>
    {
        Curve rectangle = new Rectangle3d(Plane.WorldXY, new Point3d(4.5, 4.5, 0), new Point3d(6.5, 5.5, 0)).ToNurbsCurve();
        GeometryBase[] all = [rectangle, .. more];
        Assert.That(Doc.InstanceDefinitions.Add(name, "", basePoint, all), Is.GreaterThanOrEqualTo(0));
    });

    private static void StyleFromBlock(string name, string block) =>
        Edit(Edits.AddStyle(TagStyleNamed(Starting) with { Name = name, Frame = "block", Block = block }, ObjectKind.Tag));

    /// <summary>The box of the parts with this name, where they lie in the model.</summary>
    private static BoundingBox Where(Guid tag, string part)
    {
        BoundingBox box = BoundingBox.Empty;
        foreach (GeometryBase one in PartsOf(tag, part))
        {
            box.Union(one.GetBoundingBox(true));
        }
        return box;
    }

    private (Guid Door, Guid Tag) Framed(string block = "Plate")
    {
        Wall(0, 0, 6, 0);
        Guid door = Door(3, 0);
        Mark(door, "D3");
        return (door, Tag(door, $"_Style={block}"));
    }

    /// <summary>What the core says when it refuses what the action does.</summary>
    private static string Refusal(Action action)
    {
        try
        {
            action();
        }
        catch (CoreException e)
        {
            return e.Message;
        }
        Assert.Fail("It was not refused.");
        return "";
    }

    [Test]
    public void ABlockFramesTheTextWithItsBasePointAtTheMiddleOfTheText()
    {
        Plate("Plate", new Point3d(5, 5, 0));
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        BoundingBox frame = Where(tag, "Frame"), text = Where(tag, "Text");
        Point3d at = At(tag);
        Assert.That(frame.Diagonal.X, Is.EqualTo(2).Within(1e-6), "it keeps the size it was drawn at");
        Assert.That(frame.Diagonal.Y, Is.EqualTo(1).Within(1e-6));
        // The rectangle lies from 0.5 left to 1.5 right of the base point, and from 0.5 below to 0.5 above it.
        Assert.That(frame.Center.X - at.X, Is.EqualTo(0.5).Within(1e-6));
        Assert.That(frame.Center.Y - at.Y, Is.EqualTo(0).Within(1e-6));
        Assert.That(Math.Abs(text.Center.X - at.X), Is.LessThan(0.1), "the text is at the base point");
        Assert.That(PartsOf(tag, "Frame").All(p => p is Curve or Hatch));
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }));
    }

    [Test]
    public void TheBlockTurnsWithTheTagAndSolidsAreLeftOut()
    {
        Box solid = new(Plane.WorldXY, new Interval(4, 5), new Interval(4, 5), new Interval(0, 1));
        Plate("Plate", new Point3d(5, 5, 0), solid.ToBrep());
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        Assert.That(PartsOf(tag, "Frame"), Has.Length.EqualTo(1), "the rectangle and not the solid");
        Guid wall = Wall(8, 0, 8, 6);
        Guid along = Tag(wall, "_Style=Plate _Orientation=_Aligned_with_object");
        BoundingBox turned = Where(along, "Frame");
        Assert.That(new[] { turned.Diagonal.X, turned.Diagonal.Y }, Is.EqualTo(new[] { 1.0, 2.0 }).Within(1e-6), "turned a quarter");
        Assert.That(Math.Abs(Known(along).Frame.XAxis[1]), Is.EqualTo(1).Within(1e-9), "along the wall, which runs along y");
    }

    [Test]
    public void ATagFollowsItsBlockWhenTheUserChangesOrDeletesTheBlock()
    {
        Plate("Plate", new Point3d(5, 5, 0));
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        Assert.That(Where(tag, "Frame").Diagonal.X, Is.EqualTo(2).Within(1e-6));
        OnRhino.Do(() =>
        {
            int index = Doc.InstanceDefinitions.Find("Plate").Index;
            Curve wider = new Rectangle3d(Plane.WorldXY, new Point3d(3.5, 4.5, 0), new Point3d(7.5, 5.5, 0)).ToNurbsCurve();
            Assert.That(Doc.InstanceDefinitions.ModifyGeometry(index, [wider]));
        });
        Assert.That(Where(tag, "Frame").Diagonal.X, Is.EqualTo(4).Within(1e-6), "the tag shows the block as it is now");
        AssertRight();
        OnRhino.Do(() => Doc.InstanceDefinitions.Delete(Doc.InstanceDefinitions.Find("Plate").Index, true, false));
        Assert.That(PartsOf(tag, "Frame"), Is.Empty, "a block that is gone leaves no frame");
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3" }));
    }

    [Test]
    public void TextAndHatchesOfTheBlockAreDrawnToo()
    {
        Curve outline = new Rectangle3d(Plane.WorldXY, new Point3d(4.8, 4.8, 0), new Point3d(5.2, 5.2, 0)).ToNurbsCurve();
        Hatch hatch = OnRhino.Get(() => Hatch.Create(outline, 0, 0, 1, 0.001)[0]);
        TextEntity words = OnRhino.Get(() => TextEntity.Create("AB", new Plane(new Point3d(5, 5.6, 0), Vector3d.ZAxis), Doc.DimStyles.Current, false, 0, 0));
        Plate("Plate", new Point3d(5, 5, 0), hatch, words);
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        Assert.That(PartsOf(tag, "Frame").OfType<Hatch>().Count(), Is.GreaterThanOrEqualTo(2), "the hatch and the letters of AB");
        Assert.That(PartsOf(tag, "Frame").All(p => p is Curve or Hatch), "text becomes letters");
        Assert.That(Where(tag, "Frame").Max.Y - At(tag).Y, Is.GreaterThan(0.55), "the text is above the rectangle");
    }

    [Test]
    public void ABlockThatIsGoneLeavesNoFrameAndTheStyleNeedsABlock()
    {
        Plate("Plate", new Point3d(5, 5, 0));
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        Assert.That(PartsOf(tag, "Frame"), Has.Length.EqualTo(1));
        OnRhino.Do(() => Assert.That(Doc.InstanceDefinitions.Delete(Doc.InstanceDefinitions.Find("Plate").Index, true, false)));
        SetTag(tag, "text", "%<tag>%!");
        Assert.That(PartsOf(tag, "Frame"), Is.Empty, "the block is gone");
        Assert.That(Words(tag), Is.EqualTo(new[] { "D3!" }));
        Assert.That(Refusal(() => Edit(Edits.AddStyle(TagStyleNamed(Starting) with { Name = "Nothing", Frame = "block", Block = null }, ObjectKind.Tag))),
            Does.Contain("block"));
    }

    [Test]
    public void TheStyleWindowOffersBlocksOnlyWhenTheFileHasOne()
    {
        InWindow((w, _) =>
        {
            w.Select(Starting);
            Assert.That(w.Values.Select(v => v.Label), Does.Not.Contain("Block"));
        });
        Plate("Plate", new Point3d(5, 5, 0));
        Wall(0, 0, 6, 0);
        Guid door = Door(3, 0);
        Mark(door, "D3");
        Guid tag = Tag(door);
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(Starting);
            w.Type("frame", "block");
            w.Type("block", "Plate");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(TagStyleNamed(Starting).Frame, Is.EqualTo("block"));
        Assert.That(Where(tag, "Frame").Diagonal.X, Is.EqualTo(2).Within(1e-6));
    }

    [Test]
    public void ATagRecordOfVersionTwoIsSavedAndOpenedAgain()
    {
        Plate("Plate", new Point3d(5, 5, 0));
        StyleFromBlock("Plate", "Plate");
        (_, Guid tag) = Framed();
        Assert.That(Record(tag).Text, Does.Match("\"version\"\\s*:\\s*2"));
        // AssertRight reads the document as when it is opened and compares the blocks.
        AssertRight();
    }

    [Test]
    public void ATagInABlockLooksRight()
    {
        _ = Folder;
        Curve rounded = new Rectangle3d(Plane.WorldXY, new Point3d(-0.5, -0.3, 0), new Point3d(1.1, 0.3, 0)).ToNurbsCurve();
        Curve inner = new Rectangle3d(Plane.WorldXY, new Point3d(-0.45, -0.25, 0), new Point3d(1.05, 0.25, 0)).ToNurbsCurve();
        Curve diamond = new PolylineCurve([new Point3d(-0.2, 0.35, 0), new Point3d(0.2, 0.55, 0), new Point3d(0.6, 0.35, 0), new Point3d(-0.2, 0.35, 0)]);
        OnRhino.Do(() => Assert.That(Doc.InstanceDefinitions.Add("Plaque", "", new Point3d(0.3, 0, 0), [rounded, inner, diamond]), Is.GreaterThanOrEqualTo(0)));
        StyleFromBlock("Plaque", "Plaque");
        Walls(0, 0, 8, 6);
        Guid[] doors = [Door(2, 0), Door(5, 0)];
        Mark(doors[0], "D1");
        Mark(doors[1], "D2");
        Tag(doors[0], "_Style=Plaque");
        Tag(doors[1]);
        Select();
        foreach (string mode in new[] { "Wireframe", "Shaded" })
        {
            Show("Top", new(-0.5, -1.5, 0, 8.5, 6.5, 3));
            Save($"tag-block-{mode.ToLowerInvariant()}", "Top", mode);
        }
    }

    [Test]
    public void SelectedObjectsAreTaggedAtOnceWithoutEnter()
    {
        Wall(0, 0, 6, 0);
        Guid[] doors = [Door(1, 0), Door(4, 0)];
        Array.ForEach(doors, d => Mark(d, "D4"));
        Select(doors);
        OneAction(() => Type("_-Tag"));
        Assert.That(Ids(ObjectKind.Tag).Select(t => Record(t).Host()), Is.EquivalentTo(doors));
        Assert.That(OnRhino.Get(() => Rhino.Commands.Command.InCommand()), Is.False, "no waiting for Enter");
    }
}
