using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Section drawings: what they show, and what they follow.</summary>
public sealed class SectionDrawingTests : DrawingsTest
{
    [Test]
    public void ASectionShowsWhatIsCutAndWhatIsBehindIt()
    {
        Type("_-Wall _Style Outside_wall_350_mm 0,0 8,0 8,6 0,6 0,0 _Enter _Enter");
        Type("_-Wall _Style Generic_300_mm 4,0 4,6 _Enter _Enter");
        Door(4, 3);
        Door(2, 6);
        AddBox(5, 4, 0, 7, 5, 0.75);
        AddBox(-0.175, -0.175, -0.3, 8.175, 6.175, 0);
        AddBox(1, 0.5, 0, 2, 1, 2);
        Line(-1, 3, 9, 3, 4, 6.5, "A");
        Guid drawn = default;
        OneAction(() => drawn = SectionOf("A", 12, 0));
        // The line starts 1 m in front of the first wall, so places are 1 further than in the model.
        Assert.That(IsFilled(drawn, 1, 1), "an outside wall");
        Assert.That(IsFilled(drawn, 5, 2.5), "the wall above the door");
        Assert.That(IsFilled(drawn, 5, 1), Is.False, "the opening of the door is a gap");
        Assert.That(IsFilled(drawn, 3, -0.15), "the floor");
        Assert.That(HasLine(drawn, PartKind.Beyond, 7, 0.75), "the table behind it");
        Assert.That(HasLine(drawn, PartKind.Beyond, 2.5, 2), Is.False, "the cupboard in front of it");
        Assert.That(Parts(drawn, PartKind.Layer), Has.Length.EqualTo(6), "three lines in both outside walls");
        Assert.That(Parts(drawn, PartKind.Layer).Select(p => p.GetBoundingBox(true).Diagonal.Y), Is.All.EqualTo(2.7).Within(0.002));
        Assert.That(Parts(drawn, PartKind.Symbol), Is.Empty, "a swing only shows in a plan");
        Assert.That(Says(drawn, PartKind.Title, "A - A'", 0.25), "the title");
        Assert.That(Parts(drawn, PartKind.Title)[0].GetBoundingBox(true).Max.Y, Is.LessThan(-0.3), "under the floor");
        Assert.That(Reach(drawn).Max.Y, Is.EqualTo(2.7).Within(0.002));
        Assert.That(Note(drawn), Is.EqualTo("Up to date."));
        SavePicture("section-drawing.png", new BoundingBox(11.5, -1.2, 0, 22.5, 4, 0), 1800, 850);
    }

    [Test]
    public void TheDepthAndTheEndsOfTheLineLimitTheDrawing()
    {
        AddBox(1, 2, 0, 2, 3, 1);
        AddBox(3, 6, 0, 4, 7, 1);
        AddBox(4.5, 2, 0, 9, 3, 1);
        Guid line = Line(0, 0, 5, 0, 2, 4);
        Guid drawn = SectionOf("S1", 12, 0);
        Assert.That(HasLine(drawn, PartKind.Beyond, 1.5, 1));
        Assert.That(HasLine(drawn, PartKind.Beyond, 3.5, 1), Is.False, "too far");
        Assert.That(Reach(drawn).Max.X, Is.EqualTo(5).Within(0.001), "past the end");
        // The other way there is nothing. The drawing only follows when it is asked to.
        Select(line);
        Type("_ReverseSection");
        Assert.That(Note(drawn), Does.Contain("Out of date"));
        Assert.That(HasLine(drawn, PartKind.Beyond, 1.5, 1));
        Select(drawn);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Reach(drawn).IsValid, Is.False);
    }

    [Test]
    public void LookingTheOtherWayMirrorsTheDrawing()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 1);
        Line(0, 0, 5, 0, 2, 4, "A");
        Line(0, 0, 5, 0, 2, -4, "B");
        Guid ahead = SectionOf("A", 12, 0), back = SectionOf("B", 20, 0);
        Assert.That((IsFilled(ahead, 1.5, 0.5), IsFilled(ahead, 3.5, 0.5)), Is.EqualTo((true, false)));
        Assert.That((IsFilled(back, 1.5, 0.5), IsFilled(back, 3.5, 0.5)), Is.EqualTo((false, true)));
    }

    [Test]
    public void ASlantedSectionThroughALayeredWallWithADoorIsRight()
    {
        Type("_-Wall _Style Outside_wall_350_mm 0,0 6,0 _Enter _Enter");
        Door(3, 0);
        Line(2.5, -1, 3.5, 1, 1, 1, "D");
        Guid drawn = SectionOf("D", 12, 0);
        double middle = Math.Sqrt(5) / 2;
        Assert.That(IsFilled(drawn, middle, 2.4), "the wall above the door");
        Assert.That(IsFilled(drawn, middle, 1), Is.False);
        Assert.That(Parts(drawn, PartKind.Layer), Has.Length.EqualTo(3), "only above the door");
        Assert.That(Parts(drawn, PartKind.Layer).Select(p => p.GetBoundingBox(true).Min.Y), Is.All.GreaterThan(1.99));
    }

    [Test]
    public void ADrawingGoesWhenItsSectionLineIsDeleted()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 1);
        Guid first = Line(0, 0, 5, 0, 2, 4, "A");
        Line(1.5, -2, 1.5, 2, 4, 0, "B");
        Guid drawn = SectionOf("A", 12, 0);
        Guid other = SectionOf("B", 20, 0);
        Select(first);
        Type("_Delete");
        Assert.That(History, Does.Contain("1 drawing of the section line was deleted too"));
        Assert.That(Drawings(), Is.EqualTo(new[] { other }));
        AssertRight();
        Assert.That(drawn, Is.Not.EqualTo(other));
        OneAction(() => Set(other, "title", "B again"));
    }

    [Test]
    public void ASectionLineCanBeSelectedFirst()
    {
        AddBox(1, -0.5, 0, 2, 0.5, 1);
        Select(Line(0, 0, 5, 0, 2, 4));
        Guid drawn = Draw("_-SectionDrawing 12,0");
        Assert.That(IsFilled(drawn, 1.5, 0.5));
    }

    [Test]
    public void UpdateDrawingsMakesAgainEveryDrawingOfASelectedSectionLineOnceAndSaysWhenThereIsNone()
    {
        Guid box = AddBox(1, -0.5, 0, 2, 0.5, 1);
        Guid line = Line(0, 0, 5, 0, 2, 4);
        Select(line);
        Guid drawn = Draw("_-SectionDrawing 12,0");
        Select(box);
        Type("_Move 0,0 0,0.2");
        Assert.That(Note(drawn), Does.Contain("Out of date"));
        Select(line, drawn);
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Note(drawn), Does.Not.Contain("Out of date"));
        Assert.That(History, Does.Contain("1 drawing updated"), "once, although the drawing is selected too");
        Guid alone = Line(0, 5, 5, 5, 2, 4);
        Select(alone);
        Type("_UpdateDrawings");
        Assert.That(History, Does.Contain("No drawing is made from this section line"));
    }

    [Test]
    public void WithoutASectionLineThereIsNothingToDraw()
    {
        Type("_-SectionDrawing");
        Assert.That(History, Does.Contain("There is no section line"));
    }
}
