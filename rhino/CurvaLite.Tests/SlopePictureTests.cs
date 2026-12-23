using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of sloped slabs, of walls under them and of a leaning curtain wall.</summary>
public sealed class SlopePictureTests : PicturesTest
{
    private static void GoIntoSlabs() => InWindow(ObjectKind.Opening, draft => new UI.OpeningsDialog(Doc, draft), (w, _) =>
    {
        w.Select("Standard");
        w.Type("slabs", "Yes");
    });

    /// <summary>A slab from a sloped curve, with its top rising along x from one height to another.</summary>
    private Guid Sloped(double x1, double x2, double y1, double y2, double low, double high)
    {
        Guid curve = Closed(new(x1, y1, low), new(x2, y1, high), new(x2, y2, high), new(x1, y2, low));
        Type($"_-FloorSlab _FromCurves _SelID {curve} _Enter _Enter");
        OnRhino.Do(() => Doc.Objects.Delete(curve, true));
        return Ids(ObjectKind.Slab).Last();
    }

    private void Extend(Guid wall, params Guid[] slabs) =>
        Type($"_-WallExtend _SelID {wall} _Enter _Enter {string.Join(" ", slabs.Select(s => $"_SelID {s}"))} _Enter");

    [Test]
    public void ASlopedSlabWithAnOpening()
    {
        _ = Folder;
        GoIntoSlabs();
        Sloped(0, 4, 0, 3, -0.5, 1.5);
        Make("_-Opening _Width=\"1 m\" _Height=\"1 m\" 1,1.5 2,1.5 _Enter", ObjectKind.Opening);
        AssertRight();
        // What is in the model, to tell what each line in a picture is.
        OnRhino.Do(() =>
        {
            foreach (Rhino.DocObjects.RhinoObject o in Doc.Objects)
            {
                BoundingBox b = o.Geometry.GetBoundingBox(true);
                TestContext.Progress.WriteLine($"{o.ObjectType} {Doc.Layers[o.Attributes.LayerIndex].FullPath} {o.Name} {b.Min} - {b.Max}");
            }
        });
        Views("sloped-slab-with-opening");
    }

    [Test]
    public void AWallUnderASlopedSlab()
    {
        _ = Folder;
        Guid wall = Wall(2, -1, 2, 5);
        Guid slab = Sloped(0, 4, 0, 3, 2.5, 4);
        // Turned so that it rises along the wall.
        Select(slab);
        Type("_Rotate 2,1.5 90");
        Extend(wall, slab);
        AssertRight();
        Views("wall-under-a-sloped-slab");
    }

    [Test]
    public void AWallThroughASlopedSlab()
    {
        _ = Folder;
        Sloped(0, 4, 0, 3, 0.5, 2);
        Wall(2, -1, 2, 4);
        AssertRight();
        Views("wall-through-a-sloped-slab");
    }

    [Test]
    public void AWallUnderSteppedSlabs()
    {
        _ = Folder;
        Guid wall = Wall(0, 1, 8, 1);
        Guid low = Slab(0, 0, 3, 3), high = Slab(3, 0, 6, 3);
        Set(low, "elevation", System.Text.Json.Nodes.JsonValue.Create(3.0)!);
        Set(high, "elevation", System.Text.Json.Nodes.JsonValue.Create(3.6)!);
        Extend(wall, low, high);
        AssertRight();
        Views("wall-under-stepped-slabs");
    }

    [Test]
    public void ALeaningCurtainWall()
    {
        _ = Folder;
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(
            Brep.CreateFromCornerPoints(new(0, 0, 0), new(6, 0, 0), new(6, -1.2, 3), new(0, -1.2, 3), 0.001)));
        OnRhino.Get(() => Doc.Objects.Select(surface));
        Type("_-CurtainWall _FromSurfaces _Enter");
        OnRhino.Do(() => Doc.Objects.Delete(surface, true));
        AssertRight();
        Views("leaning-curtain-wall");
    }

    private static void Views(string name)
    {
        ObjectKind[] kinds = [ObjectKind.Slab, ObjectKind.Wall, ObjectKind.CurtainWall];
        BoundingBox all = kinds.SelectMany(Ids).Select(Box).Aggregate(BoundingBox.Union);
        all.Inflate(0.4);
        foreach ((string view, string mode) in new[] { ("Perspective", "Shaded"), ("Front", "Wireframe"), ("Right", "Shaded"), ("Top", "Wireframe") })
        {
            Show(view, all);
            Save($"{name}-{view.ToLowerInvariant()}", view, mode);
        }
    }
}
