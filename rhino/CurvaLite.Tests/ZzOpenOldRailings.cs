using System.Diagnostics;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

public sealed class ZzOpenOldRailings : RailingsTest
{
    private static string Parts() => OnRhino.Get(() => string.Join("; ", Doc.Objects.OfType<InstanceObject>().Select(o =>
    {
        GeometryBase[] parts = [.. o.InstanceDefinition.GetObjects().Select(p => p.Geometry)];
        double volume = parts.OfType<Brep>().Sum(b => b.GetVolume()) + parts.OfType<Extrusion>().Sum(e => e.ToBrep().GetVolume());
        int open = parts.OfType<Brep>().Count(b => !b.IsSolid || !b.IsValid);
        return $"{parts.Length} parts, {open} open or bad, {volume:0.000000} m3";
    })));

    [Test]
    public void AFileOfTheOldVersionWithCorners()
    {
        const string File = "C:/Users/CARNAT~1/AppData/Local/Temp/claude/9b34a8cf8342c9ea/aa09118a-1f3b-4e76-ae56-bf7888cca3d6/scratchpad/old13-railings.3dm";
        if (!System.IO.File.Exists(File))
        {
            Assert.Ignore("Needs a file with railings that 0.1.3 saved.");
        }
        Stopwatch watch = Stopwatch.StartNew();
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(File, out _), Is.Not.Null);
        });
        AssertRight();
        TestContext.Progress.WriteLine($"OLDFILE open {watch.ElapsedMilliseconds} ms: {Parts()}");
        watch.Restart();
        Type("_-Update _Enter");
        AssertRight();
        TestContext.Progress.WriteLine($"OLDFILE update {watch.ElapsedMilliseconds} ms: {Parts()}");
    }
}
