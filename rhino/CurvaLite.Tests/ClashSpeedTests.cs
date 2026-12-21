using CurvaLite.Clashes;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// The check runs in the background: two hundred walls must not hold Rhino. The start of a run is the only part that
/// runs on Rhino's thread, and it has to be quick.
/// </summary>
public sealed class ClashSpeedTests : RhinoTest
{
    [Test]
    public void TwoHundredWallsDoNotHoldRhinoWhileTheCheckRuns()
    {
        OnRhino.Do(() =>
        {
            for (int i = 0; i < 200; i++)
            {
                Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(new Point3d(i * 1.0, 0, 0), new Point3d(i * 1.0 + 1.02, 4, 3))));
            }
            ClashTestStore.Put(Doc, new ClashTest { Hard = true, Running = true }, "New clash test");
        });
        System.Diagnostics.Stopwatch start = System.Diagnostics.Stopwatch.StartNew();
        OnRhino.Do(() => ClashService.Refresh(Doc));
        Assert.That(start.Elapsed.TotalSeconds, Is.LessThan(5), "the start of the run holds Rhino");
        Guid id = OnRhino.Get(() => ClashTestStore.Load(Doc).Single().Id);
        for (int waited = 0; waited < 600 && OnRhino.Get(() => ClashService.IsChecking(Doc, id)); waited++)
        {
            Thread.Sleep(100);
        }
        Assert.That(OnRhino.Get(() => ClashService.IsChecking(Doc, id)), Is.False, "the check did not finish");
        Assert.That(OnRhino.Get(() => ClashService.Clashes(Doc, id)), Has.Count.EqualTo(199));
    }
}
