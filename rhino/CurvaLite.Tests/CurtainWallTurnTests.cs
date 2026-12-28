using CurvaLite.Core;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The turn of the mullions and transoms of a curtain wall style, as typed in its window.</summary>
public sealed class CurtainWallTurnTests : CurtainWallsTest
{
    [Test]
    public void TheTurnsCanBeTypedInTheWindow()
    {
        Curtain("0,0", "6,0");
        OneAction(() => InWindow((w, draft) =>
        {
            w.Type("mullion_turn", "90");
            Assert.That(draft.Error, Is.Null);
            w.Type("transom_turn", "-90");
            Assert.That(draft.Error, Is.Null);
        }));
        CurtainWallTurns turns = StyleNamed(Glass).Turns!;
        Assert.That(turns, Is.EqualTo(new CurtainWallTurns(90, -90)));
    }
}
