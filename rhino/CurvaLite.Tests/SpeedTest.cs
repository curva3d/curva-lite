using System.Diagnostics;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// A model with 100 walls and 50 doors, and a clock. With the window shown, Rhino also draws the views, and that alone can take
/// longer than the limit. Then the limit is for what the plug-in adds to the same change of plain blocks.
/// </summary>
public abstract class SpeedTest : RhinoTest
{
    private protected const double Limit = 50;
    private protected const int Times = 21;

    /// <summary>Ten by ten rooms' worth of walls, joined, with a door in every second one.</summary>
    private protected static Guid MakeModel(string style = "Generic 300 mm")
    {
        Guid middle = Guid.Empty;
        OnRhino.Do(() =>
        {
            List<System.Text.Json.Nodes.JsonObject> edits = [];
            var wall = UI.SettingField.Starting(ObjectKind.Wall);
            wall["style"] = style;
            var door = UI.SettingField.Starting(ObjectKind.Door);
            for (int row = 0; row < 10; row++)
            {
                for (int column = 0; column < 5; column++)
                {
                    (double x, double y) = (column * 4, row * 3);
                    Guid along = Guid.NewGuid();
                    middle = row == 5 && column == 2 ? along : middle;
                    edits.Add(Core.Edits.AddWall(along, [x, y], [x + 4, y], wall));
                    edits.Add(Core.Edits.AddWall(Guid.NewGuid(), [x, y], [x, y + 3], wall));
                    edits.Add(Core.Edits.AddDoor(ObjectKind.Door, Guid.NewGuid(), [x + 2, y, 0], null, null, door));
                }
            }
            Models.For(Doc).EditAsAction("Plan", [.. edits]);
            Doc.Views.ActiveView.ActiveViewport.ZoomExtents();
        });
        AssertRight();
        Assert.That((Ids(ObjectKind.Wall).Length, Ids(ObjectKind.Door).Length), Is.EqualTo((100, 50)));
        return middle;
    }

    private protected static double Measure(string what, Func<int, double> once)
    {
        double[] times = [.. Enumerable.Range(0, Times).Select(once).Order()];
        TestContext.Out.WriteLine(
            $"{what}: median {times[Times / 2]:0.0} ms, fastest {times[0]:0.0} ms, slowest {times[^1]:0.0} ms, {Times} times");
        return times[Times / 2];
    }

    private protected static double Time(Action action)
    {
        Stopwatch watch = Stopwatch.StartNew();
        action();
        return watch.Elapsed.TotalMilliseconds;
    }

    private protected static double Run(string command) =>
        OnRhino.Get(() => Time(() => RhinoApp.RunScript(Doc.RuntimeSerialNumber, command, false)));

    private protected static string MoveBy(int i) => $"_Move 0,0 0,{(i % 2 == 0 ? "0.0" : "-0.0")}{i + 1}";

    /// <summary>The same solids and lines in blocks of other names and without records. Gives the one of the wall that is changed.</summary>
    private protected static Guid MakePlain(Guid wall) => OnRhino.Get(() =>
    {
        Dictionary<int, int> copies = [];
        Guid plain = Guid.Empty;
        InstanceObject[] blocks = [.. Doc.Objects.GetObjectList(ObjectType.InstanceReference).Cast<InstanceObject>()];
        foreach (InstanceObject block in blocks)
        {
            InstanceDefinition from = block.InstanceDefinition;
            if (!copies.TryGetValue(from.Index, out int copy))
            {
                RhinoObject[] parts = from.GetObjects();
                copy = Doc.InstanceDefinitions.Add($"Plain {copies.Count}", "", Point3d.Origin,
                    parts.Select(p => p.Geometry), parts.Select(p => p.Attributes));
                copies[from.Index] = copy;
            }
            Guid made = Doc.Objects.AddInstanceObject(copy, block.InstanceXform);
            plain = block.Id == wall ? made : plain;
        }
        foreach (InstanceObject block in blocks)
        {
            Doc.Objects.Delete(block.Id, true);
        }
        return plain;
    });
}
