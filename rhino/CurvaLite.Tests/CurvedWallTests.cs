using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curved walls: the CurveWall command, and their plan cut, as docs/behaviour/26-curved-walls.md says.</summary>
public sealed class CurvedWallTests : WindowsTest
{
    [Test]
    public void CurveWallCurvesAStraightWallThroughAPoint()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type($"_CurveWall _SelID {wall} _Enter 2,2,0"));
        AssertRight();
        // The point is on the arc, and the arc through the ends and that point is a half circle of radius 2: half of 4 pi.
        Assert.That(Volume(wall), Is.EqualTo(2 * Math.PI * 0.3 * 2.7).Within(0.01));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(1));
    }

    [Test]
    public void StraightTurnsACurvedWallStraightAgain()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type($"_CurveWall _SelID {wall} _Enter 2,2,0"));
        OneAction(() => Type($"_CurveWall _SelID {wall} _Enter _Straight"));
        AssertRight();
        AssertVolume(wall, FourMetreWall);
    }

    [Test]
    public void ACurvedWallHasItsArcsInThePlanCut()
    {
        // A wall of one layer has no line between layers, so it has no arcs to cut: this one has layers.
        Guid wall = Make("_-Wall _Style Outside_wall_350_mm 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        OneAction(() => Type($"_CurveWall _SelID {wall} _Enter 2,2,0"));
        Show("Top", new BoundingBox(0, -1, 0, 4, 3, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        PlanLines seen = OnRhino.Get(() =>
        {
            RhinoViewport view = View("Top").ActiveViewport;
            PlanLines lines = new();
            lines.Find(Models.Find(Doc), LevelViews.Cut(Doc, view)!);
            return lines;
        });
        string found = OnRhino.Get(() =>
        {
            LevelPlace level = LevelViews.Cut(Doc, View("Top").ActiveViewport)!;
            CutLines[] cut = Models.Find(Doc)!.Core.CutLines(level.CutZ, level.Z, null);
            return $"cutZ {level.CutZ}, z {level.Z}, core cut {cut.Length} ({string.Join(",", cut.Select(c => c.Id + ":" + c.Lines.Length + "/" + c.Arcs.Length))}), wall {wall}";
        });
        Assert.That(seen.CutArcs.ContainsKey(wall), Is.True,
            $"the layers of the curved wall are cut as arcs. {found}; cut lines {seen.Cut.Count}, cut arcs {seen.CutArcs.Count}");
    }
}
