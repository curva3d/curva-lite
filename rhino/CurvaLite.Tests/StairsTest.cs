using CurvaLite.Core;
using CurvaLite.UI;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with stairs.</summary>
public abstract class StairsTest : PicturesTest
{
    protected const string StairStyleName = "Concrete 150 mm";

    /// <summary>The size of a step, in metres, unless a test changes it: 15 steps for 3 m.</summary>
    protected const double Tread = 0.28, Riser = 0.2;

    /// <summary>A new stair starts with other steps. These are the ones that the tests calculate with.</summary>
    protected const string Calculated = "_Tread=\"280 mm\" _NumberOfSteps=_Automatic";

    /// <summary>How far the corner of the stair with two flights is from its start: nine treads and half the landing of 1 m.</summary>
    protected const double Corner = 3.02;

    /// <summary>A stair through these clicks, each written as x,y. The last one only gives the direction of one straight flight.</summary>
    private protected Guid Stair(string clicks, string options = "") =>
        Make($"_-Stair {Calculated} {options} {clicks} _Enter", ObjectKind.Stair);

    /// <summary>Fourteen treads along x. The click past its end finishes it.</summary>
    private protected Guid OneFlight(string options = "") => Make($"_-Stair {Calculated} {options} 0,0 9,0 _Enter", ObjectKind.Stair);

    /// <summary>Nine treads along x, a landing and four treads along y.</summary>
    private protected Guid TwoFlights(string options = "") => Make($"_-Stair {Calculated} {options} 0,0 2.5,0 2.5,9 _Enter", ObjectKind.Stair);

    /// <summary>Seven treads along x, four along y and one back.</summary>
    private protected Guid ThreeFlights(string options = "") => Make($"_-Stair {Calculated} {options} 0,0 2,0 2,1.5 -9,1.5 _Enter", ObjectKind.Stair);

    /// <summary>Where the number of a step is in a drawing whose area starts at -1,-1, for a step of the first flight along x.</summary>
    private protected static BoundingBox OnStep(int step) => new(1 + ((step - 1) * Tread), 0.5, 0, 1 + (step * Tread), 1.5, 0);

    private protected static StairFacts Facts(Guid stair) => Known(stair).Sizes!.Stair!;

    /// <summary>The points of a stair in plan, rounded.</summary>
    private protected static (double X, double Y)[] Points(Guid stair) =>
        [.. Known(stair).PathPoints!.Select(p => (Math.Round(p[0], 4), Math.Round(p[1], 4)))];

    /// <summary>How high the solid of an object is at a place in plan, or null where it is not.</summary>
    private protected static double? TopAt(Guid id, double x, double y) => OnRhino.Get(() =>
    {
        Rhino.DocObjects.InstanceObject block = (Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(id);
        Brep[] solids = [.. block.InstanceDefinition.GetObjects().Select(p => p.Geometry).OfType<Brep>().Select(b => b.DuplicateBrep())];
        foreach (Brep solid in solids)
        {
            solid.Transform(block.InstanceXform);
        }
        Point3d[] hits = Rhino.Geometry.Intersect.Intersection.ProjectPointsToBreps(solids, [new Point3d(x, y, 0)], Vector3d.ZAxis, 0.001) ?? [];
        return hits.Length == 0 ? (double?)null : Math.Round(hits.Max(h => h.Z), 4);
    });

    private protected static void InWindow(Action<StairsDialog, StyleDraft> use) =>
        InWindow(ObjectKind.Stair, draft => new StairsDialog(Doc, draft), use);

    private protected static StairStyle StyleNamed(string name) =>
        OnRhino.Get(() => (StairStyle)StyleStore.AllOf(Doc, ObjectKind.Stair).Single(s => s.Name == name));
}
