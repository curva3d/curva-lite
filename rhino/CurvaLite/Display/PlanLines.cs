using CurvaLite.Core;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// What a floor plan shows besides solids: the lines between the layers of walls, the swing of doors, the arrow and the
/// step numbers of stairs, and the lines of beams and stairs above the cut. The core is asked again when the model or the cut is another one than last time.
/// </summary>
internal sealed class PlanLines
{
    private (int Revision, double Z, double? Top) last;

    /// <summary>The lines of each object that is cut.</summary>
    public Dictionary<Guid, Point3d[][]> Cut { get; private set; } = [];

    /// <summary>The step numbers of each stair that is cut.</summary>
    public Dictionary<Guid, Text3d[]> Texts { get; private set; } = [];

    /// <summary>The lines of each beam and stair above the cut, as far as they are above.</summary>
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
        (Cut, Texts, Above) = ([], [], []);
        if (model is not null)
        {
            Units units = model.Units;
            CutLines[] cut = model.Core.CutLines(level.CutZ);
            Cut = cut.ToDictionary(c => c.Id, c => units.Lines(units.Place(c.Frame), c.Lines));
            Texts = cut.Where(c => c.Texts.Length > 0).ToDictionary(c => c.Id, c => c.Texts.Select(t => Text(t, units)).ToArray());
            Above = model.Core.Overhead(level.CutZ, top).ToDictionary(b => b.Id, b => units.Lines(Transform.Identity, b.Lines));
        }
    }

    private static Text3d Text(PlanText text, Units units) =>
        new(text.Text, new Plane(units.Point(text.At), Vector3d.ZAxis), text.Height * units.Scale)
        {
            FontFace = "Arial",
            HorizontalAlignment = TextHorizontalAlignment.Center,
            VerticalAlignment = TextVerticalAlignment.Middle,
        };
}
