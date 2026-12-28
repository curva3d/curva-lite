using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A live section through a curved wall with layers, as a picture to look at beside a straight wall's.</summary>
public sealed class CurvedWallLiveSectionTests : SectionsTest
{
    [Test]
    public void ALiveSectionThroughACurvedWallIsPicturedBesideAStraightOne()
    {
        string? folder = System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Make("_-Wall _Style Outside_wall_350_mm 0,-4 4,-4 _Enter _Enter", ObjectKind.Wall);
        Guid curved = Make("_-Wall _Style Outside_wall_350_mm 0,2 4,2 _Enter _Enter", ObjectKind.Wall);
        OneAction(() => Type($"_CurveWall _SelID {curved} _Enter 2,4,0"));
        Show("Perspective", new BoundingBox(-1, -6, 0, 5, 6, 3));
        Guid line = Line(2, -6, 2, 8, 10, 0);
        Section(line, p => p.ToggleLive());
        Select();
        OnRhino.Do(() =>
        {
            RhinoView view = View("Perspective");
            using System.Drawing.Bitmap picture = view.CaptureToBitmap(new System.Drawing.Size(1400, 900),
                Rhino.Display.DisplayModeDescription.FindByName("Shaded"));
            picture.Save(Path.Combine(folder!, "live-section-curved.png"));
        });
        Assert.That(LiveIn("Perspective"), Is.EqualTo(line), "the live section is on the line");
    }
}
