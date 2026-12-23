using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Gh;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Wall styles from a Grasshopper file (description 42, section 11).</summary>
internal abstract class GrasshopperWallFixture : MembersTest
{
    protected const string Made = "Walled";

    [SetUp]
    public void Prepare()
    {
        GhRunner.Reset();
        GhTrust.Reset();
        GhTrust.Ask = _ => true;
        OnRhino.Do(GhLoader.Ensure);
    }

    protected static T Put<T>(GH_Document document, T item, float x, float y)
        where T : IGH_DocumentObject
    {
        item.CreateAttributes();
        item.Attributes.Pivot = new System.Drawing.PointF(x, y);
        document.AddObject(item, false);
        return item;
    }

    protected static IGH_Component Part(GH_Document document, string name, float x, float y, params IGH_Param[] into)
    {
        IGH_Component made = Put(document, (IGH_Component)Grasshopper.Instances.ComponentServer.ObjectProxies.First(p => p.Desc.Name == name && !p.Obsolete).CreateInstance(), x, y);
        for (int i = 0; i < into.Length; i++)
        {
            made.Params.Input[i].AddSource(into[i]);
        }
        return made;
    }

    protected static Param_Number Number(GH_Document document, string name, double value, float y)
    {
        Param_Number number = Put(document, new Param_Number { NickName = name }, 0, y);
        number.PersistentData.Append(new Grasshopper.Kernel.Types.GH_Number(value));
        return number;
    }

    /// <summary>A solid along the path, as thick and as high as told; or, when not solid, a face along it.</summary>
    protected static byte[] Block(bool solid) => OnRhino.Get(() =>
    {
        GH_Document document = new();
        Param_Curve path = Put(document, new Param_Curve { NickName = "Path" }, 0, 0);
        Param_Number height = Number(document, "Height", 5, 50);
        Param_Number thickness = Number(document, "Thickness", 5, 100);
        IGH_Component up = Part(document, "Unit Z", 200, 50, height);
        IGH_Component made;
        if (solid)
        {
            IGH_Component half = Part(document, "Multiplication", 200, 150, thickness, Number(document, "Half", -0.5, 150));
            IGH_Component aside = Part(document, "Unit Y", 300, 150, half.Params.Output[0]);
            IGH_Component moved = Part(document, "Move", 400, 0, path, aside.Params.Output[0]);
            IGH_Component across = Part(document, "Unit Y", 300, 100, thickness);
            IGH_Component face = Part(document, "Extrude", 500, 0, moved.Params.Output[0], across.Params.Output[0]);
            made = Part(document, "Extrude", 600, 0, face.Params.Output[0], up.Params.Output[0]);
        }
        else
        {
            made = Part(document, "Extrude", 600, 0, path, up.Params.Output[0]);
        }
        Param_Brep wall = Put(document, new Param_Brep { NickName = "Body" }, 800, 0);
        wall.AddSource(made.Params.Output[0]);
        string file = File("wall.gh");
        Assert.That(new Grasshopper.Kernel.GH_DocumentIO(document).SaveQuiet(file), Is.True);
        return System.IO.File.ReadAllBytes(file);
    });

    protected static void AddStyle(bool solid)
    {
        byte[] bytes = Block(solid);
        GhStyle style = OnRhino.Get(() => GhReader.Read("wall.gh", bytes)) with { Path = "Path", Height = "Height", Thickness = solid ? "Thickness" : null };
        // The number that halves is part of the definition, not a value of walls.
        style = style with { Inputs = [.. style.Inputs.Select(i => i.Name == "Half" ? i with { Editable = "definition" } : i)] };
        GhTrust.Grant(style);
        LayerStyle basis = (LayerStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Wall).First());
        Edit(Edits.AddStyle(basis with { Name = Made, Grasshopper = style }, ObjectKind.Wall));
    }

    protected static void Hole(ObjectKind kind, double x, double y) =>
        Edit(Edits.AddDoor(kind, Guid.NewGuid(), [x, y, 0], null, null, UI.SettingField.Starting(kind)));

    /// <summary>The volume of what the block of an object shows, in cubic metres.</summary>
    protected static double Volume(Guid id, double unit) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects()
            .Select(o => o.Geometry is Extrusion e ? e.ToBrep() : o.Geometry as Brep)
            .Where(b => b is { IsSolid: true }).Sum(b => Math.Abs(b!.GetVolume()))) / Math.Pow(unit, 3);

}

/// <summary>Wall styles from a Grasshopper file (description 42, section 11).</summary>
internal sealed class GrasshopperWallTests : GrasshopperWallFixture
{
    [TestCase(UnitSystem.Meters, TestName = "AWallOfTheStyleIsCutByItsDoorWindowAndOpening")]
    [TestCase(UnitSystem.Millimeters, TestName = "TheSameWallInAMillimetreFile")]
    public void Cut(UnitSystem system)
    {
        NewModel(system);
        double unit = RhinoMath.UnitScale(UnitSystem.Meters, system);
        AddStyle(solid: true);
        Guid made = Make($"_-Wall _Style {Made} 0,0 {Text(9 * unit)},0 _Enter _Enter", ObjectKind.Wall);
        Guid plain = Make($"_-Wall _Style Generic_300_mm 0,{Text(5 * unit)} {Text(9 * unit)},{Text(5 * unit)} _Enter _Enter", ObjectKind.Wall);
        double whole = Volume(made, unit);
        Assert.That(whole, Is.EqualTo(Volume(plain, unit)).Within(1e-6), "the definition got the length, height and thickness");
        foreach (double y in new[] { 0.0, 5.0 })
        {
            Hole(ObjectKind.Door, 2, y);
            Hole(ObjectKind.Window, 4.5, y);
            Hole(ObjectKind.Opening, 7, y);
        }
        Assert.That(Volume(made, unit), Is.LessThan(whole - 0.5));
        Assert.That(Volume(made, unit), Is.EqualTo(Volume(plain, unit)).Within(1e-4), "cut as an ordinary wall is");
    }

    [Test]
    public void AShapeThatCannotBeCutStaysWhole()
    {
        NewModel(UnitSystem.Meters);
        AddStyle(solid: false);
        Guid made = Make($"_-Wall _Style {Made} 0,0 6,0 _Enter _Enter", ObjectKind.Wall);
        BoundingBox Around() => OnRhino.Get(() => Doc.Objects.FindId(made).Geometry.GetBoundingBox(true));
        Hole(ObjectKind.Door, 2, 0);
        Assert.That(Around().Max.X, Is.EqualTo(6).Within(1e-6));
        Assert.That(Around().Max.Z, Is.EqualTo(2.7).Within(1e-6));
    }
}
