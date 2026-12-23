using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// No line between touching parts that are cut the same (docs/behaviour/27, "Lines that disappear"): with the same hatch, or with no
/// hatch and the same material. Written for 0.1.4, not run yet.
/// </summary>
public sealed class CleanCutTests : MembersTest
{
    private static readonly System.Drawing.Color Blue = System.Drawing.Color.FromArgb(0, 0, 255);

    /// <summary>Without a hatch the same material counts as the same look, and another material keeps the line.</summary>
    [TestCase("Concrete", "Concrete", false)]
    [TestCase("Concrete", "Brick", true)]
    public void AColumnInAWallLosesItsLineWhenTheyHaveTheSameMaterial(string wallMaterial, string columnMaterial, bool hasLine)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid column = Make("_-Column 2,0 _Enter _Enter", ObjectKind.Column);
        Material(wall, wallMaterial);
        Material(column, columnMaterial);
        BoundingBox box = Box(column);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Assert.That(HasLine(plan, PartKind.Cut, box.Max.X + 1, 1.013), Is.EqualTo(hasLine));
        Assert.That(HasLine(plan, PartKind.Cut, 1, 1.013), "the end of the wall stays");
    }

    /// <summary>One part with a hatch and one without keep their line, whatever the material.</summary>
    [Test]
    public void AHatchAgainstNoHatchKeepsTheLine()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid column = Make("_-Column 2,0 _Enter _Enter", ObjectKind.Column);
        Material(wall, "Concrete");
        Material(column, "Concrete");
        OnRhino.Do(() =>
        {
            using SectionStyle style = new() { HatchIndex = 0, BoundaryVisible = true };
            ObjectAttributes look = Doc.Objects.FindId(column).Attributes.Duplicate();
            look.SectionAttributesSource = ObjectSectionAttributesSource.FromObject;
            look.SetCustomSectionStyle(style);
            Doc.Objects.ModifyAttributes(column, look, true);
        });
        BoundingBox box = Box(column);
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Assert.That(HasLine(plan, PartKind.Cut, box.Max.X + 1, 1.013));
    }

    /// <summary>Two layers of one wall keep their line, also with the same material.</summary>
    [Test]
    public void TheLayersOfOneWallKeepTheirLine()
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Material(wall, "Concrete");
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        Assert.That(Parts(plan, PartKind.Layer), Is.Not.Empty);
    }
    /// <summary>
    /// How much shorter the outline of one object gets where it touches another, in a cut of a vertical plane: the rule of
    /// <see cref="SameHatch"/>, tried on the cut faces, with no drawing in between.
    /// </summary>
    private static double Lost(Guid item, Guid other, Point3d at, Vector3d normal) => OnRhino.Get(() =>
    {
        Limit limit = new(at, normal, false);
        (RhinoObject Item, CutFace Face)[] faces = CutFaces.Of([Doc.Objects.FindId(item), Doc.Objects.FindId(other)], limit);
        SameHatch? same = SameHatch.In(faces);
        Transform flat = Transform.PlaneToPlane(CutPart.FrameOf(limit), Plane.WorldXY);
        Line[] outline = [.. faces.Single(f => f.Item.Id == item).Face.Edges.Select(l => new Line(flat * l.From, flat * l.To))];
        Assert.That(same, Is.Not.Null, "the parts are known to the rule");
        return outline.Sum(l => l.Length) - same!.Outside(item, outline).Sum(l => l.Length);
    });

    /// <summary>A layer of a wall and a slab that it crosses: no line where they look the same.</summary>
    [TestCase("Concrete", "Concrete", true)]
    [TestCase("Concrete", "Brick", false)]
    public void ALayerOfAWallAndASlabLoseTheirLineWhenTheyLookTheSame(string wallMaterial, string slabMaterial, bool isLost)
    {
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView = View("Top");
            View("Top").ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, 0, 1), Vector3d.ZAxis));
        });
        Guid slab = Make("_-FloorSlab 0,-1 4,1 _Enter", ObjectKind.Slab);
        Material(wall, wallMaterial);
        Material(slab, slabMaterial);
        Assert.That(Lost(slab, wall, new Point3d(2, 0, 0), Vector3d.XAxis) > 0.01, Is.EqualTo(isLost));
    }

    /// <summary>A beam that rests on a wall: no line where they look the same.</summary>
    [TestCase("Concrete", "Concrete", true)]
    [TestCase("Concrete", "Brick", false)]
    public void ABeamOnAWallLosesItsLineWhenTheyLookTheSame(string wallMaterial, string beamMaterial, bool isLost)
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid beam = Beam("0,0,2.7", "4,0,2.7");
        Material(wall, wallMaterial);
        Material(beam, beamMaterial);
        Assert.That(Lost(beam, wall, new Point3d(2, 0, 0), Vector3d.XAxis) > 0.01, Is.EqualTo(isLost));
    }

    /// <summary>A stair on a slab: the line goes when they look the same (from the help, not tried).</summary>
    [TestCase("Concrete", "Concrete", true)]
    [TestCase("Concrete", "Brick", false)]
    public void AStairOnASlabLosesItsLineWhenTheyLookTheSame(string stairMaterial, string slabMaterial, bool isLost)
    {
        Guid slab = Slab(-1, -2, 12, 2);
        Guid stair = Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair);
        Material(stair, stairMaterial);
        Material(slab, slabMaterial);
        Assert.That(Lost(stair, slab, new Point3d(0.1, 0, 0), Vector3d.XAxis) > 0.01, Is.EqualTo(isLost));
    }
}
