using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;

namespace CurvaLite.Tests;

/// <summary>Another material for the panel of one cell of one curtain wall, as docs/behaviour/15 says.</summary>
public sealed class CurtainWallCellTests : CurtainWallsTest
{
    private const string Timber = "painted_timber";

    /// <summary>The names of the materials of the panels, from the start of the curtain wall. Empty for a panel with the material of its block.</summary>
    private static string[] PanelMaterials(Guid wall) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(wall);
        return block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == "Panels")
            .OrderBy(p => p.Geometry.GetBoundingBox(block.InstanceXform).Center.X)
            .Select(p => p.Attributes.MaterialSource == ObjectMaterialSource.MaterialFromObject ? Doc.Materials[p.Attributes.MaterialIndex].Name : string.Empty)
            .ToArray();
    });

    private void Reopen()
    {
        string file = Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "cells.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
    }

    private void ChooseCells(Guid wall, string clicks, string material) =>
        OneAction(() => Type($"_-CurtainWallCellMaterial _SelID {wall} {clicks} _Enter {material}"));

    [Test]
    public void OneCellGetsAnotherMaterialAndItStaysAfterSaving()
    {
        Guid wall = Curtain("0,0", "6,0");
        ChooseCells(wall, "4.4,0,1.5", Timber);
        string[] own = [string.Empty, string.Empty, $"Curva Lite: {Timber}", string.Empty];
        Assert.That(PanelMaterials(wall), Is.EqualTo(own));
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(wall).Attributes.GetUserString("CurvaLiteCurtainWall")), Does.Contain(Timber));
        Reopen();
        Assert.That(PanelMaterials(wall), Is.EqualTo(own));
    }

    [Test]
    public void AsStyleAndAllAsStyleTakeTheChoiceAway()
    {
        Guid wall = Curtain("0,0", "6,0");
        ChooseCells(wall, "0.5,0,1.5 4.4,0,1.5", Timber);
        ChooseCells(wall, "0.5,0,1.5", "_AsStyle");
        Assert.That(PanelMaterials(wall).Count(m => m != string.Empty), Is.EqualTo(1));
        OneAction(() => Type($"_-CurtainWallCellMaterial _SelID {wall} _AllAsStyle"));
        Assert.That(PanelMaterials(wall), Is.All.Empty);
    }

    [Test]
    public void CellsCanBeOpenedDividedAndMadeOnePanelAgain()
    {
        Guid wall = Curtain("0,0", "6,0");
        int plain = PanelMaterials(wall).Length;
        ChooseCells(wall, "4.4,0,1.5", "_Empty");
        Assert.That(PanelMaterials(wall), Has.Length.EqualTo(plain - 1));
        ChooseCells(wall, "4.4,0,1.5", "_Grid 2 2");
        Assert.That(PanelMaterials(wall), Has.Length.EqualTo(plain + 3));
        ChooseCells(wall, "4.4,0,1.5", "_OnePanel");
        Assert.That(PanelMaterials(wall), Has.Length.EqualTo(plain));
    }
}
