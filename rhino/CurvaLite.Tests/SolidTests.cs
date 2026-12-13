using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// Building the core's solids in Rhino. Openings start exactly at the wall's bottom, so the wall and the
/// opening have faces in one plane.
/// </summary>
public sealed class SolidTests : RhinoTest
{
    private static readonly double[] Scales =
        [.. new[] { UnitSystem.Meters, UnitSystem.Millimeters, UnitSystem.Centimeters, UnitSystem.Feet }
            .Select(u => RhinoMath.UnitScale(UnitSystem.Meters, u))];

    /// <summary>The volume of a wall along x with doors cut out, made in a core of its own.</summary>
    private static void Check(double height, (double At, double Width, double Height, double Elevation)[] doors, double expected, double length = 6)
    {
        using CoreSession core = new();
        var settings = UI.SettingField.Starting(ObjectKind.Wall);
        settings["height"] = height;
        List<System.Text.Json.Nodes.JsonObject> edits = [Edits.AddWall(Guid.NewGuid(), [0, 0], [length, 0], settings)];
        foreach (var door in doors)
        {
            settings = UI.SettingField.Starting(ObjectKind.Door);
            (settings["width"], settings["height"], settings["elevation"]) = (door.Width, door.Height, door.Elevation);
            edits.Add(Edits.AddDoor(ObjectKind.Door, Guid.NewGuid(), [door.At, 0, 0], null, null, settings));
        }
        Changes made = core.Apply(edits);
        foreach (double scale in Scales)
        {
            List<Brep> solids = SolidBuilder.Build(made.Walls[0].Solid, scale);
            Assert.That(solids.All(s => s.IsSolid && s.IsValid && s.SolidOrientation == BrepSolidOrientation.Outward), Is.True);
            double volume = solids.Sum(s => s.GetVolume()) / Math.Pow(scale, 3);
            Assert.That(volume, Is.EqualTo(expected).Within(1e-5), $"scale {scale}");
        }
    }

    [Test]
    public void AnOpeningAtTheBottom() => Check(2.7, [(2, 0.7, 2, 0)], (6 * 2.7 - 0.7 * 2) * 0.3);

    [Test]
    public void AnOpeningOverTheWholeHeight() => Check(2, [(2, 0.7, 2, 0)], (6 * 2 - 0.7 * 2) * 0.3);

    [Test]
    public void AnOpeningUpToTheTop() => Check(2.7, [(2, 0.7, 2, 0.7)], (6 * 2.7 - 0.7 * 2) * 0.3);

    [Test]
    public void AnOpeningInTheMiddle() => Check(2.7, [(2, 0.7, 1.8, 0.5)], (6 * 2.7 - 0.7 * 1.8) * 0.3);

    [Test]
    public void TwoOpeningsThatTouch() => Check(2.7, [(2, 0.7, 2, 0), (2.7, 0.7, 2, 0)], (6 * 2.7 - 1.4 * 2) * 0.3);

    [Test]
    public void TwoOpeningsThatOverlap() => Check(2.7, [(2, 0.7, 2, 0), (2.35, 0.7, 1.8, 0)], (6 * 2.7 - 0.7 * 2 - 0.35 * 1.8) * 0.3);

    [Test]
    public void TwoOpeningsInTheSamePlace() => Check(2.7, [(2, 0.7, 2, 0), (2, 0.7, 2, 0)], (6 * 2.7 - 0.7 * 2) * 0.3);

    [Test]
    public void AnOpeningExactlyAtTheEnd() => Check(2.7, [(5.65, 0.7, 2, 0)], (6 * 2.7 - 0.7 * 2) * 0.3);

    [Test]
    public void AnOpeningOfTheWholeWall() => Check(2, [(0.6, 1.4, 2, 0)], 0, 1.2);

    [Test]
    public void OpeningsAtManyPlacesAndSizes()
    {
        Random random = new(8);
        for (int i = 0; i < 300; i++)
        {
            double height = Math.Round(2 + random.NextDouble() * 2, 2);
            List<(double, double, double, double)> doors = [];
            double at = 0;
            double cut = 0;
            while (true)
            {
                double width = Math.Round(0.5 + (random.NextDouble() * 0.9), 3);
                at += Math.Round(random.NextDouble() * 0.5, 3);
                double tall = Math.Round(Math.Min(Math.Min(height, 3), 1.8 + random.NextDouble() * 2), 3);
                if (at + width > 6)
                {
                    break;
                }
                doors.Add((at + (width / 2), width, tall, 0));
                cut += width * tall;
                at += width;
            }
            Check(height, [.. doors], ((6 * height) - cut) * 0.3);
        }
    }

    /// <summary>
    /// Walls that cross and meet, with a door, where one is moved a little each time: the corners then get
    /// every kind of small step and thin edge.
    /// </summary>
    [Test]
    public void WallsThatAreMovedALittleAtATime()
    {
        List<string> failed = [];
        int count = 0;
        for (int plan = 0; plan < 25; plan++)
        {
            using CoreSession core = new();
            var wall = UI.SettingField.Starting(ObjectKind.Wall);
            var door = UI.SettingField.Starting(ObjectKind.Door);
            Guid middle = Guid.NewGuid();
            List<System.Text.Json.Nodes.JsonObject> edits = [Edits.AddWall(middle, [8, 15], [12, 15], wall)];
            foreach ((double x, double y) in new[] { (4.0, 15.0), (12.0, 15.0), (8.0, 12.0) })
            {
                edits.Add(Edits.AddWall(Guid.NewGuid(), [x, y], [x + 4, y], wall));
            }
            foreach ((double x, double y) in new[] { (8.0, 15.0), (8.0, 12.0), (12.0, 15.0), (12.0, 12.0) })
            {
                edits.Add(Edits.AddWall(Guid.NewGuid(), [x, y], [x, y + 3], wall));
            }
            edits.AddRange(new[] { 6.0, 10.0, 14.0 }.Select(x => Edits.AddDoor(ObjectKind.Door, Guid.NewGuid(), [x, 15, 0], null, null, door)));
            Changes made = core.Apply(edits);
            for (int i = 0; i <= 40; i++)
            {
                foreach (ChangedWall changed in made.Walls.Where(w => w.ShapeChanged))
                {
                    count++;
                    try
                    {
                        SolidBuilder.Build(changed.Solid, 1);
                    }
                    catch (InvalidOperationException e)
                    {
                        failed.Add($"plan {plan} move {i}: {e.Message} {changed.Solid.GetRawText()}");
                    }
                }
                var by = new System.Text.Json.Nodes.JsonObject
                {
                    ["kind"] = "move",
                    ["by"] = Edits.Numbers(0, (i % 2 == 0 ? 0.001 : -0.001) * (i + 1), 0),
                };
                made = core.Apply([Edits.Transform([middle], by)]);
            }
        }
        Assert.That(failed, Is.Empty, $"{failed.Count} of {count} solids\n{failed.FirstOrDefault()}");
    }
}
