using CurvaLite.Core;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of the ways of making a slab.</summary>
public sealed class SlabPictureTests : PicturesTest
{
    [Test]
    public void EachWayOfMakingASlab()
    {
        _ = Folder;
        Guid bent = Closed(new(0, 0, 0), new(5, 0, 0), new(5, 2, 0), new(3, 2, 0), new(3, 4, 0), new(0, 4, 0));
        Type($"_-FloorSlab _FromCurves _SelID {bent} _SelID {Square(6, 0, 9, 4)} _Enter _Enter");
        Both("slabs-from-curves");
        NewModel(Rhino.UnitSystem.Meters);
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreatePlanarBreps(
            [Curve(0, 0, 8, 5), Curve(1, 1, 3, 3), Curve(5, 2, 7, 4)], 0.001)[0]));
        Type($"_-FloorSlab _FromSurface _SelID {surface} _Enter _Enter");
        Both("slab-from-surface");
        NewModel(Rhino.UnitSystem.Meters);
        Type("_-FloorSlab _3Point 0,0 6,3 4,7 _Enter");
        Both("slab-three-points");
        NewModel(Rhino.UnitSystem.Meters);
        Guid slab = Slab(0, 0, 8, 5);
        Area("SlabSubtract", slab, Closed(new(3, -1, 2), new(4, -1, 2), new(5, 6, 2), new(4, 6, 2)));
        Both("slab-in-two-pieces");
        Select(slab);
        Both("slab-in-two-pieces-selected");
        NewModel(Rhino.UnitSystem.Meters);
        Guid[] two = [Slab(0, 0, 3, 3), Slab(3.5, 0, 6.5, 3)];
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Layer", Edits.SetSlabLayer([two[1]], 0, 0.3)));
        Save("slabs-with-another-layer-thickness", "Perspective", "Shaded", new BoundingBox(0, 0, -0.5, 6.5, 3, 0.2));
        Save("slabs-with-another-layer-thickness-front", "Front", "Wireframe", new BoundingBox(2, 0, -0.6, 4.5, 3, 0.1));
        Form window = OnRhino.Get(() =>
        {
            SettingsPage page = new(ObjectKind.Slab);
            page.Show(Doc, [two[1]]);
            Form form = new() { Title = "Slab", Content = (Control)page.PageControl, ClientSize = new Eto.Drawing.Size(360, 640), ShowActivated = false };
            form.Show();
            return form;
        });
        Picture(window, "slab-panel.png");
    }

    private static Curve Curve(double x1, double y1, double x2, double y2) =>
        new Rectangle3d(Plane.WorldXY, new Interval(x1, x2), new Interval(y1, y2)).ToNurbsCurve();

    private static void Both(string name)
    {
        BoundingBox all = Ids(ObjectKind.Slab).Select(Box).Aggregate(BoundingBox.Union);
        Save($"{name}-3d", "Perspective", "Shaded", all);
        Save($"{name}-top", "Top", "Wireframe", all);
    }

    private static void Save(string name, string view, string mode, BoundingBox box)
    {
        box.Inflate(0.3);
        Show(view, box);
        Save(name, view, mode);
    }
}
