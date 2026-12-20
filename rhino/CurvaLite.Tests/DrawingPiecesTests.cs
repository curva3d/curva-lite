using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A section drawing of a section line with jogs: each piece cuts along itself and the pieces stand side by side.</summary>
public sealed class DrawingPiecesTests : DrawingsTest
{
    [Test]
    public void EachPieceCutsAlongItselfAndTheyStandSideBySide()
    {
        AddBox(0.5, -0.5, 0, 1.5, 0.5, 1);
        AddBox(2.5, 0.5, 0, 3.5, 1.5, 1);
        Make("_-SectionLine 0,0 2,0 2,1 4,1 _Enter 1,3 A", ObjectKind.Section);
        Guid drawn = SectionOf("A", 12, 0);
        Assert.That(IsFilled(drawn, 1, 0.5), "cut by the first piece");
        Assert.That(IsFilled(drawn, 3, 0.5), "cut by the second piece, which is a step further");
        Assert.That(Note(drawn), Is.EqualTo("Up to date."));
    }
}
