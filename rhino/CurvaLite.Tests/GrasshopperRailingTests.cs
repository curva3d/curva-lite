using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Gh;
using CurvaLite.UI;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Railing styles from a Grasshopper file (description 42, section 11).</summary>
public sealed class GrasshopperRailingTests : MembersTest
{
    private const string Made = "Fenced";

    [SetUp]
    public void Prepare()
    {
        GhRunner.Reset();
        GhTrust.Reset();
        GhTrust.Ask = _ => true;
        OnRhino.Do(GhLoader.Ensure);
    }

    private static T Put<T>(GH_Document document, T item, float x, float y)
        where T : IGH_DocumentObject
    {
        item.CreateAttributes();
        item.Attributes.Pivot = new System.Drawing.PointF(x, y);
        document.AddObject(item, false);
        return item;
    }

    private static IGH_Component Part(GH_Document document, string name, float x, float y) =>
        Put(document, (IGH_Component)Grasshopper.Instances.ComponentServer.ObjectProxies.First(p => p.Desc.Name == name && !p.Obsolete).CreateInstance(), x, y);

    /// <summary>A wall without thickness along the path, as high as the input Height, and the length of the path.</summary>
    private static byte[] Fence() => OnRhino.Get(() =>
    {
        GH_Document document = new();
        Param_Curve path = Put(document, new Param_Curve { NickName = "Path" }, 0, 0);
        Param_Number height = Put(document, new Param_Number { NickName = "Height" }, 0, 50);
        height.PersistentData.Append(new Grasshopper.Kernel.Types.GH_Number(5));
        IGH_Component up = Part(document, "Unit Z", 200, 50);
        up.Params.Input[0].AddSource(height);
        IGH_Component pull = Part(document, "Extrude", 400, 0);
        pull.Params.Input[0].AddSource(path);
        pull.Params.Input[1].AddSource(up.Params.Output[0]);
        IGH_Component along = Part(document, "Length", 400, 100);
        along.Params.Input[0].AddSource(path);
        Param_Brep fence = Put(document, new Param_Brep { NickName = "Fence" }, 600, 0);
        fence.AddSource(pull.Params.Output[0]);
        Param_Number length = Put(document, new Param_Number { NickName = "Run" }, 600, 100);
        length.AddSource(along.Params.Output[0]);
        string file = File("fence.gh");
        Assert.That(new Grasshopper.Kernel.GH_DocumentIO(document).SaveQuiet(file), Is.True);
        return System.IO.File.ReadAllBytes(file);
    });

    private static void AddStyle()
    {
        byte[] bytes = Fence();
        GhStyle style = OnRhino.Get(() => GhReader.Read("fence.gh", bytes));
        style = style with { Path = "Path", Height = "Height" };
        GhTrust.Grant(style);
        RailingStyle basis = (RailingStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Railing).First());
        Edit(Edits.AddStyle(basis with { Name = Made, Grasshopper = style }, ObjectKind.Railing));
    }

    private static BoundingBox Around(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id).Geometry.GetBoundingBox(true));

    private static void Is3By4(Guid id, double unit, double height)
    {
        BoundingBox box = Around(id);
        Assert.That(box.Min.DistanceTo(new Point3d(0, 0, 0)), Is.LessThan(1e-6 * unit));
        Assert.That(box.Max.DistanceTo(new Point3d(3, 4, height) * unit), Is.LessThan(1e-6 * unit), box.Max.ToString());
    }

    [TestCase(UnitSystem.Meters, TestName = "ARailingOfTheStyleFollowsItsPathAndHeight")]
    [TestCase(UnitSystem.Millimeters, TestName = "TheSameInAMillimetreFile")]
    public void Follows(UnitSystem system)
    {
        NewModel(system);
        double unit = RhinoMath.UnitScale(UnitSystem.Meters, system);
        AddStyle();
        Guid railing = Make($"_-Railing _Style={Made} 0,0 {Text(3 * unit)},0 {Text(3 * unit)},{Text(4 * unit)} _Enter _Enter", ObjectKind.Railing);
        Is3By4(railing, unit, 1);
        // The height of the object is the height that the definition is told.
        OneAction(() => PanelTests.Change(ObjectKind.Railing, [railing], "height", (1.5 * unit).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Is3By4(railing, unit, 1.5);
    }

    [Test]
    public void ACurtainWallOfSuchAStyleFollowsItsLineAndHeight()
    {
        NewModel(UnitSystem.Millimeters);
        byte[] bytes = Fence();
        GhStyle style = OnRhino.Get(() => GhReader.Read("fence.gh", bytes)) with { Path = "Path", Height = "Height" };
        GhTrust.Grant(style);
        CurtainWallStyle basis = (CurtainWallStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.CurtainWall).First());
        Edit(Edits.AddStyle(basis with { Name = Made, Grasshopper = style }, ObjectKind.CurtainWall));
        Guid wall = Make($"_-CurtainWall _Style={Made} 0,0 3000,0 _Enter", ObjectKind.CurtainWall);
        BoundingBox box = Around(wall);
        Assert.That(box.Min.DistanceTo(Point3d.Origin), Is.LessThan(1e-3));
        Assert.That(box.Max.DistanceTo(new Point3d(3000, 0, 3000)), Is.LessThan(1e-3), box.Max.ToString());
    }

    [Test]
    public void TheWizardLinksThePathAndTheHeightAndTheStyleWindowHasNoPostsOrInfill()
    {
        string file = File("linked.gh");
        System.IO.File.WriteAllBytes(file, Fence());
        OnRhino.Do(() =>
        {
            using GhWizard wizard = new(Doc, "Railing", null, [], alongPath: true);
            wizard.Open(file);
            Assert.That((wizard.Chosen!.Path, wizard.Chosen!.Height), Is.EqualTo(("Path", "Height")));
            Assert.That(wizard.Chosen!.Listed, Is.Empty, "the object sets both");
            wizard.SetHeight(null);
            Assert.That(wizard.Chosen!.Listed.Select(i => i.Name), Is.EqualTo(new[] { "Height" }));
        });
        AddStyle();
        InWindow(ObjectKind.Railing, draft => new RailingsDialog(Doc, draft), (window, draft) =>
        {
            window.Select(Made);
            Assert.That(window.Values.Select(v => v.Label), Does.Contain("Height").And.None.EqualTo("Infill").And.None.EqualTo("Distance of posts"));
            Assert.That(window.Message, Does.Contain("fence.gh"));
            window.Select(draft.Styles[0].Name);
            Assert.That(window.Values.Select(v => v.Label), Does.Contain("Infill"));
        });
    }
}
