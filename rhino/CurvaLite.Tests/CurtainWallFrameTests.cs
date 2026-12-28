using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The frame round the edge of a curtain wall style, as typed in its window.</summary>
public sealed class CurtainWallFrameTests : CurtainWallsTest
{
    [Test]
    public void TheFrameCanBeLeftOutAndItsProfileTypedInTheWindow()
    {
        Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("frame", "No");
            Assert.That(draft.Error, Is.Null);
            w.Type("frame", "Yes");
            w.Type("frame_width", "80 mm");
            Assert.That(draft.Error, Is.Null);
            w.Type("frame_depth", "0.2");
            Assert.That(draft.Error, Is.Null);
        }));
        CurtainWallFrame frame = StyleNamed(Glass).Frame!;
        Assert.That(frame.On, Is.True);
        Assert.That(frame.Sides, Is.EqualTo(new CurtainWallProfile(0.08, 0.2)));
        Assert.That(frame.TopAndBottom, Is.EqualTo(frame.Sides), "one profile until OPO takes two");
    }

    [Test]
    public void AFrameLeftOutIsSavedAsOff()
    {
        Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, _) => w.Type("frame", "No")));
        Assert.That(StyleNamed(Glass).Frame!.On, Is.False);
    }
}
