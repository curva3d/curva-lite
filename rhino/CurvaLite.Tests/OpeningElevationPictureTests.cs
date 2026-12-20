using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of opening elevations, to look at.</summary>
public sealed class OpeningElevationPictureTests : TablesTest
{
    [Test]
    public void OpeningElevationsLookRight()
    {
        _ = Folder;
        Walls(0, 0, 10, 6);
        Guid[] doors = [Door(2, 0), Door(5, 0), Door(8, 6)];
        PanelTests.Change(ObjectKind.Door, [doors[2]], "width", "0.9");
        PanelTests.Change(ObjectKind.Door, [doors[2]], "hinge", "end");
        Guid[] windows =
        [
            Make($"_-Window {WindowSize} 0,2 -1,2 _Enter", ObjectKind.Window),
            Make($"_-Window {WindowSize} 0,4 -1,4 _Enter", ObjectKind.Window),
            Make($"_-Window {WindowSize} 10,3 11,3 _Enter", ObjectKind.Window),
            Make($"_-Window {WindowSize} 3,6 3,7 _Enter", ObjectKind.Window),
        ];
        PanelTests.Change(ObjectKind.Window, [windows[2]], "style", "Two leaves");
        PanelTests.Change(ObjectKind.Window, [windows[3]], "style", "Fixed pane");
        Select([.. doors, .. windows]);
        Type("_OpeningElevation 0,-6,0 20,-6,0");
        BoundingBox all = OnRhino.Get(() => DrawingMaker.All(Doc).Where(d => d.Record.IsElevation)
            .Select(d => d.Block.Geometry.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union));
        all.Inflate(0.5);
        Select();
        SavePicture("elevations-drawings.png", all, 2400, 1000);
        OnPaper("elevations-on-paper-1-50.png", all);
        Show("Top", new(-2, -8, 0, 14, 8, 3));
        Save("elevations-top-technical", "Top", "Technical");
        Plan(-2, -2, 12, 8, 20, 0);
        SavePicture("elevations-plan-drawing-with-tags.png", new BoundingBox(19, -1, 0, 35, 11, 0), 1800, 1400);
    }
}
