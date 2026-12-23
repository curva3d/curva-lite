using CurvaLite.Core;
using CurvaLite.Gh;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Furniture and annotation styles from a Grasshopper file (description 42).</summary>
public sealed class GrasshopperFurnitureTests : MembersTest
{
    private const string Made = "Made";

    [SetUp]
    public void Prepare()
    {
        GhRunner.Reset();
        GhTrust.Reset();
        GhTrust.Ask = _ => true;
        OnRhino.Do(GhLoader.Ensure);
    }

    private void AddStyle(string kind = "Furniture")
    {
        string file = File("table.gh");
        System.IO.File.WriteAllBytes(file, GrasshopperStyleTests.BoxFile("table.gh"));
        OneAction(() => Type($"_-GrasshopperStyle _{kind} \"{file}\" {Made} _EditableWidth=Object _EditableHeight=Style _Enter"));
    }

    private static FurnitureStyle Style(ObjectKind kind = ObjectKind.Furniture) =>
        (FurnitureStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, kind).Single(s => s.Name == Made));

    private static BoundingBox Around(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id).Geometry.GetBoundingBox(true));

    private static Vector3d Size(Guid id) => Around(id).Diagonal;

    private Guid Place(string options = "") =>
        Make($"_-Furniture _Style={Made} {options} 0,0 _Enter _Enter", ObjectKind.Furniture);

    [TestCase(UnitSystem.Meters, TestName = "FurnitureOfSuchAStyleHasTheShapeOfTheDefinitionAndItsOwnValues")]
    [TestCase(UnitSystem.Millimeters, TestName = "TheSameFurnitureInAMillimetreFile")]
    public void Follows(UnitSystem system)
    {
        NewModel(system);
        double unit = RhinoMath.UnitScale(UnitSystem.Meters, system);
        AddStyle();
        Guid table = Place();
        Vector3d first = Size(table);
        double[] size = Style().Size;
        // A style is at least a millimetre wide, and this small table is less in a file in millimetres.
        Assert.That(size[0], Is.EqualTo(Math.Max(first.X / unit, 0.001)).Within(1e-9), "the outline of the style is that of the shape");
        Assert.That(first.Z, Is.EqualTo(size[2] * unit).Within(1e-6));
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Furniture);
            page.Show(Doc, [table]);
            Assert.That(page.GhValues!.Rows.Select(r => r.Name), Does.Contain("Width"));
            page.GhValues.Enter("Width", "0.8");
        });
        Assert.That(Size(table).X, Is.EqualTo(2 * first.X).Within(1e-6));
        Assert.That(Size(table).Z, Is.EqualTo(first.Z).Within(1e-6));
    }

    [Test]
    public void ItsScaleStretchesTheShape()
    {
        NewModel(UnitSystem.Meters);
        AddStyle();
        Vector3d plain = Size(Place());
        Vector3d larger = Size(Place("_Scale=2,2,2"));
        Assert.That(larger.X, Is.EqualTo(2 * plain.X).Within(1e-6));
        Assert.That(larger.Z, Is.EqualTo(2 * plain.Z).Within(1e-6));
    }

    [Test]
    public void TheStyleWindowShowsTheInputsAndNoBlocks()
    {
        NewModel(UnitSystem.Meters);
        AddStyle();
        double height = Style().Size[2];
        InWindow(ObjectKind.Furniture, draft => new FurnitureDialog(Doc, draft), (window, draft) =>
        {
            window.Select(Made);
            Assert.That(window.Values.Select(v => v.Label), Does.Not.Contain("Block for the model").And.Not.Contain("Width"));
            Assert.That(window.Message, Does.Contain("table.gh"));
            ((Eto.Forms.NumericStepper)window.StyleInputs["Height"]).Value = 6;
            Assert.That(((FurnitureStyle)draft.Styles.Single(s => s.Name == Made)).Size[2], Is.EqualTo(2 * height).Within(1e-6));
        });
    }

    [Test]
    public void AnAnnotationCanHaveSuchAStyle()
    {
        NewModel(UnitSystem.Meters);
        AddStyle("Annotation");
        Guid note = Make($"_-Annotation _Style={Made} 0,0 _Enter _Enter", ObjectKind.Annotation);
        Assert.That(Size(note).X, Is.EqualTo(Style(ObjectKind.Annotation).Size[0]).Within(1e-6));
    }
}
