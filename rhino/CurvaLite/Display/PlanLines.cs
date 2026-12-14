using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// What a floor plan shows besides solids: the lines between the layers of walls, the swing of doors, and the lines of the
/// beams above the cut. The core is asked again when the model or the cut is another one than last time.
/// </summary>
internal sealed class PlanLines
{
    private (int Revision, double Z, double? Top) last;

    /// <summary>The lines of each object that is cut.</summary>
    public Dictionary<Guid, Point3d[][]> Cut { get; private set; } = [];

    /// <summary>The line of each beam above the cut, as far as it is above.</summary>
    public Dictionary<Guid, Point3d[][]> Above { get; private set; } = [];

    public void Find(DocumentModel? model, LevelPlace level)
    {
        // What belongs to the next level is not shown.
        double? top = level.Height is { } height ? level.Z + height : null;
        (int, double, double?) wanted = (model?.Revision ?? 0, level.CutZ, top);
        if (wanted == last)
        {
            return;
        }
        last = wanted;
        (Cut, Above) = ([], []);
        if (model is not null)
        {
            Units units = model.Units;
            Cut = model.Core.CutLines(level.CutZ).ToDictionary(c => c.Id, c => units.Lines(units.Place(c.Frame), c.Lines));
            Above = model.Core.Overhead(level.CutZ, top).ToDictionary(b => b.Id, b => units.Lines(Transform.Identity, b.Lines));
        }
    }
}
