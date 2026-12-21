using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What Curva Lite keeps of a file goes when the file closes.</summary>
public sealed class ClosingTests : SpacesTest
{
    [Test]
    public void NothingOfAClosedFileIsKept()
    {
        Wall(0, 0, 4, 0);
        uint closed = OnRhino.Get(() =>
        {
            Guid solid = Doc.Objects.AddBox(new Box(Plane.WorldXY, new Interval(0, 1), new Interval(2, 3), new Interval(0, 3)));
            SpatialElements.Set(Doc.Objects.FindId(solid), true);
            SpatialElements.Around(Doc);
            LevelStore.Of(Doc);
            CutActiveView(Doc);
            return Doc.RuntimeSerialNumber;
        });
        Assert.That(OnRhino.Get(() => (SpatialElements.Kept, LevelViews.Kept)), Is.EqualTo((1, 1)));
        NewModel(UnitSystem.Meters);
        Assert.That(OnRhino.Get(() => Models.All.Any(m => m.Doc.RuntimeSerialNumber == closed)), Is.False);
        Assert.That(OnRhino.Get(() => (SpatialElements.Kept, LevelViews.Kept, DrawingLayers.Waiting)), Is.EqualTo((0, 0, 0)));
    }

    [Test]
    public void TheCutsOfTheReferencePlansAndTheChosenOutlineGoWithTheirFile()
    {
        OnRhino.Do(() =>
        {
            _ = Display.ReferencePlans.Cut(Doc, Guid.NewGuid(), 0.5);
            Display.BuildingOutlines.Chosen = Guid.NewGuid();
            _ = Display.BuildingOutlines.Lines(Doc);
            Assert.That((Display.ReferencePlans.Kept, Display.BuildingOutlines.Kept), Is.GreaterThanOrEqualTo((1, 1)));
        });
        NewModel(UnitSystem.Meters);
        Assert.That(OnRhino.Get(() => (Display.ReferencePlans.Kept, Display.BuildingOutlines.Kept, Display.BuildingOutlines.Chosen)), Is.EqualTo((0, 0, (Guid?)null)));
    }

    /// <summary>Rhino can report the objects of a file as deleted after it said that the file closed.</summary>
    [Test]
    public void AnObjectThatGoesAfterItsFileClosedMakesNoNewModel()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OnRhino.Do(() =>
        {
            RhinoObject block = Doc.Objects.FindId(wall);
            Models.Close(Doc);
            Watcher.Touch(block);
            Assert.That(Models.Find(Doc), Is.Null);
            Models.Read(Doc);
            Assert.That(Models.Find(Doc)?.Get(wall), Is.Not.Null, "the file is opened again");
            Watcher.Touch(block);
            Assert.That(Models.Find(Doc)!.Changes.Any, Is.True);
        });
        AssertVolume(wall, FourMetreWall);
    }

    /// <summary>Cut the active view at a level, so that its heights are asked for.</summary>
    private static void CutActiveView(RhinoDoc doc)
    {
        Rhino.Display.RhinoViewport view = doc.Views.ActiveView.ActiveViewport;
        LevelViews.SetCut(view, LevelStore.Of(doc).Places.First().Id);
        Assert.That(LevelViews.Bands(doc, view), Is.Not.Null);
    }
}
