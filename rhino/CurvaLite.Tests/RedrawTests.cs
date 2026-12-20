using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// How long one change takes with the views on the screen, and how often they are drawn for it. The same change of plain blocks
/// with the same geometry, which the plug-in knows nothing of, is what Rhino needs by itself.
/// </summary>
public sealed class RedrawTests : SpeedTest
{
    private sealed class Counter : DisplayConduit
    {
        public int Drawn { get; private set; }

        protected override void PreDrawObjects(DrawEventArgs e) => Drawn++;
    }

    private readonly Dictionary<string, (double Time, double Drawn)> found = [];

    /// <summary>The median time of a change, and the most views that were drawn for one.</summary>
    private void Note(string what, Func<int, double> once)
    {
        Counter counter = new();
        OnRhino.Do(() => counter.Enabled = true);
        List<int> drawn = [];
        double time = Measure(what, i =>
        {
            int before = OnRhino.Get(() => counter.Drawn);
            double took = once(i);
            drawn.Add(OnRhino.Get(() => counter.Drawn) - before);
            return took;
        });
        OnRhino.Do(() => counter.Enabled = false);
        TestContext.Out.WriteLine($"   views drawn for one: {string.Join(" ", drawn)}");
        found[what] = (time, drawn.Max());
    }

    [Test]
    public void AChangeDrawsTheViewsNoMoreThanRhinoDoes()
    {
        Guid wall = MakeModel();
        int views = OnRhino.Get(() => Doc.Views.Count(v => v.MainViewport.Size.Width > 0));
        TestContext.Out.WriteLine($"{views} views, window shown: {TestWindow.IsWanted}");
        double Edit(int i, double from, bool isDrawn) => OnRhino.Get(() => Time(() =>
        {
            Doc.Views.EnableRedraw(isDrawn, false, false);
            Models.Find(Doc)!.EditAsAction("End", Core.Edits.MoveWallEnd(wall, "end", [12, from + (i * 0.011)]));
            Doc.Views.EnableRedraw(true, false, false);
        }));
        Note("our end point, nothing drawn", i => Edit(i, 15, false));
        Note("our end point", i => Edit(i, 15.5, true));
        Note("only drawing", _ => OnRhino.Get(() => Time(() => Doc.Views.Redraw())));
        Select(wall);
        Note("our end point, selected", i => Edit(i, 16, true));
        Note("our move", i => Run(MoveBy(i)));
        Note("our undo", _ => Run("_Undo"));
        AssertRight();
        Guid plain = MakePlain(wall);
        Select(plain);
        double Shift(bool isDrawn) => OnRhino.Get(() => Time(() =>
        {
            uint record = Doc.BeginUndoRecord("Shift");
            // As any program has to do it: a definition with the new shape, the block with it, and the old definition gone.
            InstanceDefinition old = ((InstanceObject)Doc.Objects.FindId(plain)).InstanceDefinition;
            RhinoObject[] parts = old.GetObjects();
            GeometryBase[] shapes = [.. parts.Select(p => p.Geometry.Duplicate())];
            Array.ForEach(shapes, s => s.Translate(0, 0.001, 0));
            int made = Doc.InstanceDefinitions.Add($"Shifted {Guid.NewGuid()}", "", Point3d.Origin, shapes, parts.Select(p => p.Attributes));
            Transform place = ((InstanceObject)Doc.Objects.FindId(plain)).InstanceXform;
            Doc.Objects.Replace(plain, new InstanceReferenceGeometry(Doc.InstanceDefinitions[made].Id, place), true);
            Doc.InstanceDefinitions.Delete(old.Index, true, true);
            Doc.EndUndoRecord(record);
            if (isDrawn)
            {
                Doc.Views.Redraw();
            }
        }));
        Note("plain edit, no redraw asked", _ => Shift(false));
        Note("plain edit", _ => Shift(true));
        Note("plain move", i => Run(MoveBy(i)));
        Note("plain undo", _ => Run("_Undo"));
        Note("plain, only drawing", _ => OnRhino.Get(() => Time(() => Doc.Views.Redraw())));
        double move = found["our move"].Time - found["plain move"].Time, undo = found["our undo"].Time - found["plain undo"].Time;
        double edit = found["our end point"].Time - found["plain edit"].Time;
        TestContext.Out.WriteLine($"Our share: end point {edit:0.0} ms, move {move:0.0} ms, undo {undo:0.0} ms");
        Assert.That(found["our end point"].Drawn, Is.LessThanOrEqualTo(views), "each view once");
        Assert.That(found["our move"].Drawn, Is.LessThanOrEqualTo(found["plain move"].Drawn));
        Assert.That(found["our undo"].Drawn, Is.LessThanOrEqualTo(found["plain undo"].Drawn));
        Assert.That(new[] { edit, move, undo, found["our end point, nothing drawn"].Time }, Is.All.LessThan(Limit));
    }
}
