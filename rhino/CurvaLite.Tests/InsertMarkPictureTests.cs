using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The mark at the insertion point of a column is seen in a floor plan, as a picture of the view shows, and nowhere else.</summary>
public sealed class InsertMarkPictureTests : SectionsTest
{
    private static bool IsRed(System.Drawing.Color c) => c.R > 200 && c.G < 60 && c.B < 60;

    /// <summary>How many red pixels a view shows near a point.</summary>
    private static int Reds(string view, Point3d at) => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        Point2d place = seen.ActiveViewport.WorldToClient(at);
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName("Wireframe"));
        int count = 0;
        for (int x = Math.Max(0, (int)place.X - 40); x < Math.Min(picture.Width, (int)place.X + 40); x++)
        {
            for (int y = Math.Max(0, (int)place.Y - 40); y < Math.Min(picture.Height, (int)place.Y + 40); y++)
            {
                count += IsRed(picture.GetPixel(x, y)) ? 1 : 0;
            }
        }
        return count;
    });

    [Test]
    public void ANewColumnStartsWithTheTriangleAndItIsSeenInAFloorPlanOnly()
    {
        Guid column = Make("_-Column 3,3 _Enter _Enter", ObjectKind.Column);
        Assert.That(Setting(column, "insert_mark")!.GetValue<string>(), Is.EqualTo("triangle"));
        Point3d at = new(3, 3, 0);
        Show("Top", new BoundingBox(0, 0, 0, 6, 6, 3));
        Assert.That(Reds("Top", at), Is.GreaterThan(10), "a triangle in the floor plan");
        Show("Perspective", new BoundingBox(0, 0, 0, 6, 6, 3));
        Assert.That(Reds("Perspective", at), Is.Zero, "no mark in perspective");
        Show("Top", new BoundingBox(0, 0, 0, 6, 6, 3));
        OneAction(() => PanelTests.Change(ObjectKind.Column, [column], "insert_mark", "Circle"));
        Assert.That(Reds("Top", at), Is.GreaterThan(10), "a circle");
        OneAction(() => PanelTests.Change(ObjectKind.Column, [column], "insert_mark", "None"));
        Assert.That(Reds("Top", at), Is.Zero, "no mark");
    }
}
