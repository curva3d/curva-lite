using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Solids that an object carries are kept in its frame, which turns and moves with it but is never mirrored. When Rhino mirrors the
/// object, the solids have to be mirrored too: each goes where the mirror puts it, seen from the new frame of the object.
/// </summary>
internal static class MirroredSolids
{
    /// <summary>The core's edit that puts the solids of mirrored objects where the mirror puts them.</summary>
    /// <param name="reflected">The objects, how Rhino moved their blocks, and the frame that each stood in before.</param>
    public static JsonObject[] Edits(DocumentModel model, IEnumerable<(Guid Id, Transform Move, Frame Old)> reflected)
    {
        List<(Guid Object, Guid Solid, string Blob, double Volume)> replaced = [];
        foreach ((Guid id, Transform move, Frame old) in reflected)
        {
            if (model.Get(id) is not { } now
                || CarriedSolids.Of(JsonDocument.Parse(now.Record.Text).RootElement, now.Frame) is not { } carried
                || !model.Units.Place(now.Frame).TryGetInverse(out Transform inverse))
            {
                continue;
            }
            // From the frame that it was in, through what Rhino did to it, into the frame that it is in now.
            Transform turned = inverse * move * model.Units.Place(old);
            foreach (CarriedSolid solid in carried.Items.Where(i => i.Way is CarriedSolids.Add or CarriedSolids.Subtract or CarriedSolids.Base))
            {
                List<Brep> parts = SolidBlob.Decode(solid.Solid, model.UnitsOf(id));
                parts.ForEach(p =>
                {
                    p.Transform(turned);
                    if (p.SolidOrientation == BrepSolidOrientation.Inward)
                    {
                        p.Flip();
                    }
                });
                replaced.Add((id, solid.Id, SolidBlob.Encode(parts, model.UnitsOf(id)), solid.Volume));
            }
        }
        return replaced.Count == 0 ? [] : [SolidEdits.Replace(replaced)];
    }
}
