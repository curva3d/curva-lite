using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Blocks that styles name go along when styles are written to a file and taken from it, as docs/behaviour/41 section 9 says.</summary>
public sealed class StyleBlockTests : MembersTest
{
    private string folder = "";

    [SetUp]
    public void MakeBlocksAndFolder()
    {
        folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "curvalite-blocks-" + Guid.NewGuid().ToString("N")[..8])).FullName;
        OnRhino.Do(() =>
        {
            Box box = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 0.9));
            Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin, [box.ToBrep()]);
            Doc.InstanceDefinitions.Add("Table", "", Point3d.Origin, [box.ToBrep()]);
        });
        AddStyle("Chairs", "Chair");
        AddStyle("Tables", "Table");
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(folder, true);

    private static void AddStyle(string name, string block)
    {
        (double[] size, double[] origin) = BlockLibrary.Measure(Doc, block);
        FurnitureStyle style = new(ObjectKind.Furniture.Key(), name, size, origin, new BlockSource(block, null));
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Style", Edits.AddStyle(style, ObjectKind.Furniture)));
    }

    private static bool Has(string block) => OnRhino.Get(() => Doc.InstanceDefinitions.Find(block) is { IsDeleted: false });

    private static void Remove(string block) => OnRhino.Do(() => Doc.InstanceDefinitions.Delete(Doc.InstanceDefinitions.Find(block).Index, true, false));

    [Test]
    public void AFileOfStylesHasTheBlocksThatTheChosenStylesNameAndTheyComeBackWhenTheDocumentLacksThem()
    {
        string path = Path.Combine(folder, "styles.json");
        Type($"_-StylesExport _Enter \"{path}\"");
        JsonObject file = (JsonObject)JsonNode.Parse(System.IO.File.ReadAllText(path))!;
        Assert.That(((JsonArray)file["blocks"]!).Select(b => (string)b!["name"]!), Is.EquivalentTo(new[] { "Chair", "Table" }));
        Remove("Chair");
        Remove("Table");
        Assert.That((Has("Chair"), Has("Table")), Is.EqualTo((false, false)));
        OneAction(() => Type($"_-StylesImport \"{path}\" Furniture Chairs"));
        Assert.That((Has("Chair"), Has("Table")), Is.EqualTo((true, false)), "only the block of the chosen style");
        double height = OnRhino.Get(() => Doc.InstanceDefinitions.Find("Chair").GetObjects().Select(o => o.Geometry.GetBoundingBox(true).Max.Z).Max());
        Assert.That(height, Is.EqualTo(0.9).Within(1e-6 * Units.Of(Doc).Scale));
    }

    [Test]
    public void ABlockThatTheDocumentHasIsLeftAsItIs()
    {
        string path = Path.Combine(folder, "styles.json");
        Type($"_-StylesExport _Enter \"{path}\"");
        int before = OnRhino.Get(() => Doc.InstanceDefinitions.Find("Chair").GetObjects().Length);
        OnRhino.Do(() => Doc.InstanceDefinitions.ModifyGeometry(Doc.InstanceDefinitions.Find("Chair").Index, [new Line(0, 0, 0, 1, 0, 0).ToNurbsCurve(), new Line(0, 0, 0, 0, 1, 0).ToNurbsCurve()]));
        Type($"_-StylesImport \"{path}\" _Enter");
        Assert.That(OnRhino.Get(() => Doc.InstanceDefinitions.Find("Chair").GetObjects().Length), Is.EqualTo(2));
        Assert.That(before, Is.EqualTo(1));
    }
}
