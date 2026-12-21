using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>
/// Makes the shape of an object from its Grasshopper definition. It is kept apart from what the core builds, so that another way of
/// making a shape from outside, such as a block, can fill <see cref="Shape.Ready"/> in the same way.
/// </summary>
internal static class GhShapes
{
    /// <summary>The shape for what the core says, or null when it could not be made. The user is told why.</summary>
    /// <param name="model">The document.</param>
    /// <param name="member">A column or beam of a Grasshopper style.</param>
    /// <param name="style">The style in its record.</param>
    public static Shape? Make(DocumentModel model, ChangedMember member, GhStyle style)
    {
        GhRun run = member.Grasshopper!;
        try
        {
            if (!GhTrust.Allowed(style))
            {
                return null;
            }
            GhResult result = GhRunner.Run(run.Key, style, run.Values);
            return new Shape(ObjectRecord.FromMember(member.Record).Kind, [], member.Length / member.Scale, member.Scale)
            {
                Ready = [.. result.Copies(style.Pieces.Where(p => p.Model).Select(p => p.Name))],
                ReadyPreview = [.. result.Copies(style.Pieces.Where(p => p.Preview).Select(p => p.Name))],
                ReadyKey = run.Key,
                Looks = member.Looks,
            };
        }
        catch (GhException e)
        {
            model.Report([new Problem(Guid.Empty, e.Message)]);
        }
        catch (Exception e) when (e is IOException or FileNotFoundException or InvalidOperationException or FormatException)
        {
            // Grasshopper's library is missing, or the file is damaged.
            model.Report([new Problem(Guid.Empty, $"Grasshopper could not run the definition: {e.Message}")]);
        }
        return null;
    }

    /// <summary>The Grasshopper style in the record of a column.</summary>
    public static GhStyle StyleOf(ChangedMember member) =>
        member.Record.GetProperty("style").GetProperty("grasshopper").Deserialize<GhStyle>(CoreSession.Names)!;

    /// <summary>The numbers that the definition gave for an object, or none when it did not run in this session.</summary>
    public static IReadOnlyDictionary<string, double> Numbers(Tracked tracked) =>
        tracked.GhKey is { } key && GhRunner.Known(key) is { } result ? result.Numbers : new Dictionary<string, double>();
}
