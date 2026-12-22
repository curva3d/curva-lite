using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What a table can read of the plain Rhino objects of a file.</summary>
public sealed class PlainObjectTests : TablesTest
{
    [Test]
    public void PointsCurvesAndSolidsAreReadWithTheirLengthsAndVolumesInMetres()
    {
        Guid curve = OnRhino.Get(() =>
        {
            Guid id = Doc.Objects.AddLine(new Point3d(0, 0, 0), new Point3d(2, 0, 0));
            Doc.Objects.AddPoint(new Point3d(1, 1, 0));
            Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(0, 0, 0, 1, 2, 3)));
            return id;
        });
        System.Text.Json.Nodes.JsonArray rows = OnRhino.Get(() => PlainObjects.Read(Doc));
        string[] kinds = [.. rows.Select(r => (string)r!["kind"]!).Order()];
        Assert.That(kinds, Is.EqualTo(new[] { "curve", "point", "polysurface" }));
        Assert.That((double)rows.Single(r => (string)r!["id"]! == curve.ToString())!["length"]!, Is.EqualTo(2).Within(1e-9));
        Assert.That((double)rows.Single(r => (string)r!["kind"]! == "polysurface")!["volume"]!, Is.EqualTo(6).Within(1e-6));
    }
}
