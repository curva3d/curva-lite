using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>The control point in the middle of each solid that an object carries, which moves that solid inside the object.</summary>
internal static class SolidHandles
{
    /// <summary>The middle of each solid text, in metres in the frame of its object. Redraws ask for it again and again.</summary>
    private static readonly ConcurrentDictionary<string, double[]> Middles = new();

    /// <summary>One control point for each added or subtracted solid, in the order they were attached.</summary>
    public static Handle[] Of(Tracked item, Units units)
    {
        if (!Has(item) || CarriedSolids.Of(JsonDocument.Parse(item.Record.Text).RootElement, item.Frame) is not { } carried)
        {
            return [];
        }
        Transform place = units.Place(item.Frame);
        return [.. carried.Items.Where(i => i.Way is CarriedSolids.Add or CarriedSolids.Subtract)
            .Select((solid, number) => (Solid: solid, Number: number, Middle: Middle(solid.Solid)))
            .Where(s => s.Middle is not null)
            .Select(s => new Handle(item.Record.Id, HandleKind.SolidPoint, place * units.Point(s.Middle!), Vector3d.Zero)
            {
                Solid = s.Solid.Id,
                OfPath = (s.Number, $"Solid{s.Number + 1}"),
            })];
    }

    private static bool Has(Tracked item) => item.Kind is not (ObjectKind.Space or ObjectKind.Tag or ObjectKind.Section or ObjectKind.Guide)
        && item.Record.Text.Contains("\"solids\"", StringComparison.Ordinal);

    private static double[]? Middle(string blob)
    {
        if (Middles.TryGetValue(blob, out double[]? known))
        {
            return known;
        }
        BoundingBox box = BoundingBox.Empty;
        foreach (Brep solid in SolidBlob.Decode(blob, new Units(1)))
        {
            box.Union(solid.GetBoundingBox(true));
        }
        if (!box.IsValid)
        {
            return null;
        }
        Point3d middle = box.Center;
        return Middles[blob] = [middle.X, middle.Y, middle.Z];
    }

    /// <summary>The edit that puts the solid of a control point where the cursor is. It moves by what the point moved.</summary>
    /// <param name="to">Where the point goes, in metres.</param>
    public static JsonObject Edit(Handle handle, double[] to, RhinoDoc doc)
    {
        DocumentModel model = Models.For(doc);
        Tracked item = model.Get(handle.Id) ?? throw new InvalidOperationException();
        CarriedSolid solid = CarriedSolids.Of(JsonDocument.Parse(item.Record.Text).RootElement, item.Frame)!.Items.Single(i => i.Id == handle.Solid);
        Transform place = model.Units.Place(item.Frame);
        place.TryGetInverse(out Transform back);
        // The move in the frame of the object, which turns with it.
        Vector3d by = back * (model.Units.Point(to) - handle.Place);
        List<Brep> moved = SolidBlob.Decode(solid.Solid, model.UnitsOf(handle.Id));
        moved.ForEach(b => b.Translate(by));
        return SolidEdits.Replace([(handle.Id, solid.Id, SolidBlob.Encode(moved, model.UnitsOf(handle.Id)), solid.Volume)]);
    }
}
