using System.Drawing;
using CurvaLite.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>A solid with a section style that a drawing cuts.</summary>
/// <param name="Item">The object that it is a part of.</param>
/// <param name="Look">Its section style.</param>
/// <param name="Colour">The colour of the solid, for what the style leaves open.</param>
/// <param name="Loops">The closed outlines of the cut, flat.</param>
/// <param name="Hatched">What it is for other parts with the same hatch, or null without a hatch.</param>
internal sealed record StyledCut(Guid Item, CutLook Look, Color Colour, Curve[] Loops, HatchedPart? Hatched);

/// <summary>A solid that is cut and has no section style: it has its own lines still, and can lose them to what looks the same.</summary>
/// <param name="Hatched">What the solid is, with its material.</param>
/// <param name="Loops">Where it is cut.</param>
internal sealed record PlainCut(HatchedPart Hatched, Curve[] Loops);

/// <summary>The fills, hatches and outlines of what has a section style, the same as in the views.</summary>
/// <param name="cuts">The solids.</param>
/// <param name="origin">Where the hatches start.</param>
/// <param name="unit">How many of the document's units are in a metre.</param>
/// <param name="tolerance">How exactly lines are cut.</param>
internal sealed class CutStyles(StyledCut[] cuts, PlainCut[] plain, Point3d origin, double unit, double tolerance)
{
    private readonly SameHatch same = SameHatch.Of(
        [
            .. cuts.Where(c => c.Hatched is not null).Select(c => c.Hatched! with { Edges = [.. c.Loops.SelectMany(Edges)] }),
            .. plain.Select(c => c.Hatched with { Edges = [.. c.Loops.SelectMany(Edges)] }),
        ], unit);

    private readonly ILookup<Guid, CutLook> looks = cuts.ToLookup(c => c.Item, c => c.Look);

    /// <summary>What is drawn of one outline of an object.</summary>
    public IEnumerable<DrawnPart> Outline(Guid item, Curve outline)
    {
        if (!looks.Contains(item))
        {
            if (!same.Has(item))
            {
                return [new DrawnPart(PartKind.Cut, outline)];
            }
            Line[] all = [.. Edges(outline)];
            List<Line> kept = same.Outside(item, all);
            return (kept.SequenceEqual(all) ? [outline] : Curve.JoinCurves(kept.Select(l => new LineCurve(l)), tolerance)).Select(c => new DrawnPart(PartKind.Cut, c));
        }
        (bool hasOutline, Color? colour, double width) = CutLook.OutlineOf([.. looks[item]]);
        if (!hasOutline)
        {
            return [];
        }
        Line[] whole = [.. Edges(outline)];
        List<Line> left = same.Outside(item, whole);
        IEnumerable<Curve> curves = left.SequenceEqual(whole) ? [outline] : Curve.JoinCurves(left.Select(l => new LineCurve(l)), tolerance);
        return curves.Select(c => new DrawnPart(PartKind.Cut, c, colour, width == 1 ? null : width * DrawingBlocks.Weight(PartKind.Cut)));
    }

    /// <summary>The fills and the lines of the hatches.</summary>
    /// <param name="area">What the drawing shows.</param>
    /// <param name="fill">Makes a fill of a face.</param>
    /// <param name="cover">The columns that stand in an object. Its hatch is left out there.</param>
    public IEnumerable<DrawnPart> Inside(AreaTrim area, Func<Brep, Hatch?> fill, Func<Guid, ColumnCover> cover)
    {
        foreach (StyledCut cut in cuts)
        {
            CutLook look = cut.Look;
            foreach (Brep face in (Brep.CreatePlanarBreps(cut.Loops, tolerance) ?? []).SelectMany(area.Inside))
            {
                if ((look.IsSolid || look.Mode != SectionBackgroundFillMode.None) && fill(face) is { } made)
                {
                    // Without a colour it is the usual grey.
                    yield return new DrawnPart(PartKind.Fill, made, look switch
                    {
                        { IsSolid: true } => look.Lines ?? cut.Colour,
                        { Mode: SectionBackgroundFillMode.SolidColor } => look.Back ?? cut.Colour,
                        _ => null,
                    });
                }
                GeometryBase[] hatch = look.IsSolid ? [] : look.Fill(face, origin);
                foreach (GeometryBase line in hatch)
                {
                    IEnumerable<GeometryBase> pieces = line is Curve curve ? cover(cut.Item).Outside(curve) : [line];
                    foreach (GeometryBase piece in pieces)
                    {
                        yield return new DrawnPart(PartKind.Hatch, piece, look.Lines ?? cut.Colour);
                    }
                }
            }
        }
    }

    private static IEnumerable<Line> Edges(Curve loop) => CutFaces.ToPolyline(loop)?.GetSegments() ?? [];
}
