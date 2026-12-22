using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Plan drawings: what they show.</summary>
public sealed class PlanDrawingTests : DrawingsTest
{
    /// <summary>Two rooms with layered walls, doors, an opening, a table and a column.</summary>
    private void MakeRooms()
    {
        Type("_-Wall _Style Outside_wall_350_mm 0,0 8,0 8,6 0,6 0,0 _Enter _Enter");
        Type("_-Wall _Style Generic_300_mm 4,0 4,6 _Enter _Enter");
        // The doors start 50% open, which puts the handle where a plan sees it beyond the cut. These are shut.
        Guid[] doors = [Door(2, 0), Door(4, 3)];
        PanelTests.Change(ObjectKind.Door, doors, "aperture", "0");
        Opening(6, 0);
        AddBox(1, 4, 0, 2.5, 5, 0.75);
        OnRhino.Do(() => Doc.Objects.AddBrep(new Cylinder(new Circle(new Point3d(6, 3, 0), 0.25), 3).ToBrep(true, true)));
    }

    [Test]
    public void APlanShowsLayeredWallsDoorsOpeningsAndPlainObjects()
    {
        MakeRooms();
        Guid plan = default;
        OneAction(() => plan = Plan(-1, -2, 9, 7, 12, 0));
        Assert.That(OnRhino.Get(() => Placed(plan).Block.InstanceXform * Point3d.Origin), Is.EqualTo(new Point3d(12, 0, 0)));
        // The drawing starts at the corner of its area, so places in it are 1 and 2 further than in the model.
        Assert.That(HasLine(plan, PartKind.Cut, 1.5, 1.825), "the outside of a wall");
        Assert.That(IsFilled(plan, 1.5, 2), "the wall is filled");
        Assert.That(Parts(plan, PartKind.Layer), Has.Length.EqualTo(20), "three lines in four walls: one wall has two gaps, and the innermost line stops at two walls");
        Assert.That(IsFilled(plan, 7, 2), Is.False, "the opening is a gap");
        Assert.That(HasLine(plan, PartKind.Cut, 7, 1.825), Is.False, "without a line across");
        Assert.That(Parts(plan, PartKind.Symbol), Has.Length.EqualTo(4), "a leaf and a swing for two doors");
        Assert.That(IsFilled(plan, 7, 5), "the column is cut");
        Assert.That(HasLine(plan, PartKind.Beyond, 2.75, 6), "the table is seen");
        Assert.That(IsFilled(plan, 2.75, 6.5), Is.False, "and not cut");
        // The handles of the doors lie under the cut too.
        BoundingBox side = new(2.7, 5.99, -1, 2.8, 6.01, 1);
        Assert.That(Parts(plan, PartKind.Beyond).Count(p => BoundingBox.Intersection(p.GetBoundingBox(true), side).IsValid), Is.EqualTo(1), "nothing is drawn twice");
        Assert.That(Says(plan, PartKind.Title, LevelName(GroundFloor), 0.25), "the title");
        Assert.That(Parts(plan, PartKind.Boundary), Has.Length.EqualTo(1), "a new plan shows its border");
        Assert.That(Reach(plan).Diagonal.Z, Is.LessThan(1e-6), "it is flat");
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        SavePicture("plan-drawing.png", new BoundingBox(9.5, -1, 0, 24.5, 9, 0));
        SavePicture("plan-and-model.png", new BoundingBox(-1, -2, 0, 22.5, 9.5, 0));
    }

    [Test]
    public void EachViewDepthShowsWhatItSays()
    {
        Guid upper = AddLevel(3);
        AddLevel(6);
        Wall(0, 0, 4, 0);
        // On the ground floor, under it, on the upper level, through its cut, and above that.
        AddBox(1, 1, 0, 2, 2, 0.5);
        AddBox(5, 1, -2, 6, 2, -1);
        AddBox(3, 1, 3, 4, 2, 3.8);
        AddBox(3, 3, 3, 4, 4, 5.5);
        AddBox(6, 3, 5, 7, 4, 5.5);
        Guid plan = Plan(-1, -1, 8, 8, 12, 0, $"_Level {UI.SettingField.AsOption(LevelName(upper))}");
        Assert.That(DrawingSetting(plan, "level")!.GetValue<string>(), Is.EqualTo(upper.ToString()));
        string Seen() => string.Concat(
            HasLine(plan, PartKind.Cut, 4.5, 4) ? "cut " : "", HasLine(plan, PartKind.Beyond, 4.5, 2) ? "upper " : "",
            HasLine(plan, PartKind.Beyond, 2.5, 2) ? "ground " : "", HasLine(plan, PartKind.Beyond, 3, 0.85) ? "wall " : "",
            HasLine(plan, PartKind.Beyond, 6.5, 2) ? "cellar " : "", HasLine(plan, PartKind.Beyond, 7.5, 4) ? "above" : "");
        Assert.That(Seen(), Is.EqualTo("cut upper ground wall cellar "), "it starts as the live plan");
        Set(plan, "view_depth", "Level");
        Assert.That(Seen(), Is.EqualTo("cut upper "), "Level");
        Set(plan, "view_depth", "Level below");
        Assert.That(Seen(), Is.EqualTo("cut upper ground wall "), "Level below");
        Set(plan, "view_depth", "Unlimited");
        Assert.That(Seen(), Is.EqualTo("cut upper ground wall cellar "), "Unlimited");
        OneAction(() => Set(plan, "view_depth", "No projection"));
        Assert.That(Seen(), Is.EqualTo("cut "), "No projection");
        Assert.That(IsFilled(plan, 4.5, 4.5));
    }

    /// <summary>What is under something else is hidden, and lines that cross the edge of the area stop there.</summary>
    [Test]
    public void HiddenEdgesAndWhatIsOutsideTheAreaAreLeftOut()
    {
        AddBox(1, 1, 0.5, 5, 3, 0.8);
        AddBox(2, 1.5, 0, 3, 2.5, 0.4);
        AddBox(6, 1, 0, 9, 2, 3);
        Guid plan = Plan(0, 0, 4, 5, 12, 0);
        Assert.That(HasLine(plan, PartKind.Beyond, 2, 1), "the table top");
        Assert.That(HasLine(plan, PartKind.Beyond, 2.5, 1.5), Is.False, "what is under it");
        Assert.That(Reach(plan).Max.X, Is.EqualTo(4).Within(0.001));
        Assert.That(HasLine(plan, PartKind.Beyond, 4, 2), Is.False, "the edge of the area is no edge of the table");
        Guid half = Plan(0, 0, 7.5, 1.5, 12, 8);
        Assert.That(IsFilled(half, 7, 1.2), "a cut solid is filled up to the edge");
        Assert.That(Reach(half).Max.DistanceTo(new Point3d(7.5, 1.5, 0)), Is.LessThan(0.001));
    }

    [Test]
    public void WhatIsHiddenOrDoesNotPrintIsLeftOut()
    {
        Guid[] boxes = [.. Enumerable.Range(0, 7).Select(i => AddBox(i * 2, 0, 0, (i * 2) + 1, 1, 3))];
        Line(0, 3, 12, 3, 5, 5);
        OnRhino.Do(() =>
        {
            void Change(int box, Action<ObjectAttributes> change)
            {
                ObjectAttributes attributes = Doc.Objects.FindId(boxes[box]).Attributes.Duplicate();
                change(attributes);
                Doc.Objects.ModifyAttributes(boxes[box], attributes, true);
            }
            int off = Doc.Layers.Add(new Layer { Name = "Off", IsVisible = false });
            int noPrint = Doc.Layers.Add(new Layer { Name = "No print", PlotWeight = -1 });
            int parent = Doc.Layers.Add(new Layer { Name = "Parent", IsVisible = false });
            int child = Doc.Layers.Add(new Layer { Name = "Child", ParentLayerId = Doc.Layers[parent].Id });
            Doc.Objects.Hide(boxes[1], true);
            Change(2, a => a.LayerIndex = off);
            Change(3, a => a.LayerIndex = noPrint);
            Change(4, a => a.LayerIndex = child);
            Change(5, a => (a.PlotWeightSource, a.PlotWeight) = (ObjectPlotWeightSource.PlotWeightFromObject, -1));
            Doc.Objects.Lock(boxes[6], true);
            Doc.Objects.AddTextDot("A dot", new Point3d(1, 2, 0));
        });
        Guid plan = Plan(-1, -1, 14, 8, 0, 20);
        Assert.That(Enumerable.Range(0, 7).Select(i => IsFilled(plan, (i * 2) + 1.5, 1.5)),
            Is.EqualTo(new[] { true, false, false, false, false, false, true }));
        Assert.That(Reach(plan).Max.Y, Is.EqualTo(2).Within(0.001), "no section line and no dot");
        Guid second = Plan(-1, 10, 14, 30, 0, 40);
        Assert.That(Reach(second).IsValid, Is.False, "a drawing does not show other drawings");
        Assert.That(Says(second, PartKind.Title, LevelName(GroundFloor), 0.25), "only its own title");
    }

    [Test]
    public void BlocksSurfacesMeshesAndCurvesAreDrawn()
    {
        OnRhino.Do(() =>
        {
            int off = Doc.Layers.Add(new Layer { Name = "Off", IsVisible = false });
            int block = Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin,
                [Brep.CreateFromBox(new BoundingBox(0, 0, 0, 1, 1, 3)), Brep.CreateFromBox(new BoundingBox(0, 2, 0, 1, 3, 3))],
                [new ObjectAttributes(), new ObjectAttributes { LayerIndex = off }]);
            Doc.Objects.AddInstanceObject(block, Transform.Translation(1, 0, 0));
            Doc.Objects.AddSurface(Surface.CreateExtrusion(new LineCurve(new Point3d(4, 0, 0), new Point3d(5, 1, 0)), new Vector3d(0, 0, 3)));
            Doc.Objects.AddMesh(Mesh.CreateFromBox(new BoundingBox(6, 0, 0, 7, 1, 3), 1, 1, 1));
            Doc.Objects.AddCircle(new Circle(new Point3d(9, 0.5, 0), 0.5));
            Doc.Objects.AddSubD(SubD.CreateFromMesh(Mesh.CreateFromBox(new BoundingBox(10, 0, 0, 12, 2, 3), 1, 1, 1)));
            Doc.Objects.AddExtrusion(Extrusion.Create(new Circle(new Point3d(14, 1, 0), 0.5).ToNurbsCurve(), 3, true));
        });
        Guid plan = Plan(0, -1, 16, 5, 0, 20);
        Assert.That(IsFilled(plan, 1.5, 1.5), "the block");
        Assert.That(IsFilled(plan, 1.5, 3.5), Is.False, "its part on a layer that is off");
        Assert.That(HasLine(plan, PartKind.Cut, 4.5, 1.5), "the surface is a line");
        Assert.That(IsFilled(plan, 6.5, 1.5), "the mesh");
        Assert.That(HasLine(plan, PartKind.Beyond, 9, 1), "the circle on the floor");
        Assert.That(IsFilled(plan, 11, 2), "the SubD");
        Assert.That(IsFilled(plan, 14, 2), "the extrusion");
    }

    [Test]
    public void TheCutCanHaveItsOwnHeightAndTheBoundaryCanBeShown()
    {
        AddBox(1, 1, 0, 2, 2, 2);
        Guid plan = Plan(0, 0, 4, 3, 12, 0);
        Assert.That(IsFilled(plan, 1.5, 1.5));
        Set(plan, "cut_plane_height", "2.5");
        Assert.That(IsFilled(plan, 1.5, 1.5), Is.False);
        Assert.That(HasLine(plan, PartKind.Beyond, 1.5, 1));
        OneAction(() => Set(plan, "cut_plane_height", ""));
        Assert.That(IsFilled(plan, 1.5, 1.5), "it follows the level again");
        OneAction(() => Set(plan, "show_boundary", "No"));
        Assert.That(Parts(plan, PartKind.Boundary), Is.Empty);
        OneAction(() => Set(plan, "show_boundary", "Yes"));
        Assert.That(HasLine(plan, PartKind.Boundary, 2, 3) && HasLine(plan, PartKind.Boundary, 4, 1));
        OneAction(() => Set(plan, "title", "Ground floor 1:100"));
        Assert.That(Says(plan, PartKind.Title, "Ground floor 1:100", 0.25), "the title");
        Assert.That(IsFilled(plan, 1.5, 1.5), "the lines stay");
        Set(plan, "title", "");
        Assert.That(Parts(plan, PartKind.Title), Is.Empty);
    }

    [Test]
    public void ADrawingLiesOnTheConstructionPlaneAndOnTheCurrentLayer()
    {
        AddBox(1, 1, 0, 2, 2, 2);
        int layer = OnRhino.Get(() => Doc.Layers.Add("Sheets", System.Drawing.Color.Red));
        OnRhino.Do(() =>
        {
            Doc.Layers.SetCurrentLayerIndex(layer, true);
            View("Front").ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, -5, 0), Vector3d.XAxis, Vector3d.ZAxis));
        });
        Activate("Front");
        // The area is given in the model, whatever plane is active.
        Guid plan = Plan("w0,0,0 w4,3,0 10,1");
        Assert.That(OnRhino.Get(() => Placed(plan).Block.Attributes.LayerIndex), Is.EqualTo(layer));
        Plane at = OnRhino.Get(() => Placed(plan).Plane());
        Assert.That(at.Origin.DistanceTo(new Point3d(10, -5, 1)), Is.LessThan(1e-9), at.ToString());
        Assert.That(at.ZAxis.IsParallelTo(-Vector3d.YAxis), Is.EqualTo(1), at.ToString());
        Assert.That(IsFilled(plan, 1.5, 1.5));
    }

    private Guid Plan(string points) => Draw($"_-PlanDrawing {points}");
}
