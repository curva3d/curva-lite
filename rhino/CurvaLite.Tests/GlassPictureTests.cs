using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A railing with a glass or a mesh panel is seen as one closed surface between its posts; one with balusters lets the view through.</summary>
public sealed class GlassPictureTests : RailingsTest
{
    /// <summary>How much of the space between the posts, above the gap at the bottom and below the rail, a front view fills, from 0 to 1.</summary>
    private static double Filled() => OnRhino.Get(() =>
    {
        RhinoView seen = View("Front");
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName("Shaded"));
        System.Drawing.Color back = picture.GetPixel(2, 2);
        Point2d low = seen.ActiveViewport.WorldToClient(new Point3d(0.6, 0, 0.3)), high = seen.ActiveViewport.WorldToClient(new Point3d(2.4, 0, 0.85));
        int filled = 0, all = 0;
        for (int x = (int)Math.Min(low.X, high.X); x < (int)Math.Max(low.X, high.X); x += 2)
        {
            for (int y = (int)Math.Min(low.Y, high.Y); y < (int)Math.Max(low.Y, high.Y); y += 2)
            {
                all++;
                filled += picture.GetPixel(x, y).ToArgb() != back.ToArgb() ? 1 : 0;
            }
        }
        return (double)filled / all;
    });

    [Test]
    public void AGlassAndAMeshPanelAreSeenAsOneSurfaceAndBalustersLetTheViewThrough()
    {
        Railing("0,0 3,0");
        Show("Front", new BoundingBox(-0.2, -1, -0.2, 3.2, 1, 1.4));
        double balusters = Filled();
        Assert.That(balusters, Is.LessThan(0.6), "balusters");
        foreach (string infill in new[] { RailingStyle.Glass, RailingStyle.Mesh })
        {
            OneAction(() => InWindow((w, draft) => w.Type("infill", infill)));
            Show("Front", new BoundingBox(-0.2, -1, -0.2, 3.2, 1, 1.4));
            Assert.That(Filled(), Is.GreaterThan(0.95), infill);
        }
    }
}
