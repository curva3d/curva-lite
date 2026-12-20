using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// Solids as text, so that the core can keep them in the record of an object without knowing what they are: Rhino's own
/// description of each solid, packed. Lengths are in metres.
/// </summary>
internal static class SolidBlob
{
    /// <summary>The text for these solids, which are in the document's unit, put into metres.</summary>
    public static string Encode(IEnumerable<Brep> solids, Units units)
    {
        Transform metres = Transform.Scale(Point3d.Origin, 1 / units.Scale);
        string[] each = [.. solids.Select(s =>
        {
            using Brep copy = s.DuplicateBrep();
            copy.Transform(metres);
            return copy.ToJSON(new SerializationOptions());
        })];
        byte[] json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(each));
        using MemoryStream packed = new();
        using (GZipStream zip = new(packed, CompressionLevel.Optimal, true))
        {
            zip.Write(json);
        }
        return Convert.ToBase64String(packed.ToArray());
    }

    /// <summary>The solids of a text, in the document's unit. Nothing for a text that cannot be read.</summary>
    public static List<Brep> Decode(string blob, Units units)
    {
        List<Brep> solids = [];
        try
        {
            using MemoryStream packed = new(Convert.FromBase64String(blob));
            using GZipStream zip = new(packed, CompressionMode.Decompress);
            using StreamReader reader = new(zip, Encoding.UTF8);
            string[] each = JsonSerializer.Deserialize<string[]>(reader.ReadToEnd()) ?? [];
            Transform larger = Transform.Scale(Point3d.Origin, units.Scale);
            foreach (string json in each)
            {
                if (Rhino.Runtime.CommonObject.FromJSON(json) is Brep brep)
                {
                    brep.Transform(larger);
                    solids.Add(brep);
                }
            }
        }
        catch (Exception e) when (e is FormatException or JsonException or InvalidDataException)
        {
            return [];
        }
        return solids;
    }
}
