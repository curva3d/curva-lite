using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the stair styles.</summary>
internal sealed class StairsDialog : ValuesWindow<StairStyle>
{
    public StairsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("slab_thickness", "Slab thickness", s => s.SlabThickness, (s, v) => s with { SlabThickness = v });
        AddToggle("boards", "Treads and risers as boards, without a slab", s => s.Boards is not null,
            (s, v) => s with { Boards = v ? s.Boards ?? StairBoards.Starting : null });
        AddBoard("tread_thickness", "Tread board thickness", b => b.TreadThickness, (b, v) => b with { TreadThickness = v });
        AddBoard("nosing", "Nosing", b => b.Nosing, (b, v) => b with { Nosing = v });
        AddBoard("riser_thickness", "Riser board thickness (0 is open)", b => b.RiserThickness, (b, v) => b with { RiserThickness = v });
        AddToggle("shows_arrow", "Arrow in plans", s => s.ShowsArrow, (s, v) => s with { ShowsArrow = v });
        AddToggle("shows_numbers", "Step numbers in plans", s => s.ShowsNumbers, (s, v) => s with { ShowsNumbers = v });
        foreach (string part in StairParts)
        {
            AddText($"material_{part.Replace(' ', '_').ToLowerInvariant()}", $"{part} material",
                s => s.PartMaterials?.GetValueOrDefault(part) ?? "", (s, v) => WithMaterial(s, part, v.Trim()));
        }
        AddToggle("curved_landings", "Curved landing edges", s => s.CurvedLandings, (s, v) => s with { CurvedLandings = v });
        AddToggle("comfort_rule", "Comfort rule", s => s.ComfortRule, (s, v) => s with { ComfortRule = v });
        AddLength("comfort_lowest", "Lowest sum", s => s.ComfortLowest, (s, v) => s with { ComfortLowest = v });
        AddLength("comfort_highest", "Highest sum", s => s.ComfortHighest, (s, v) => s with { ComfortHighest = v });
        // The tree of the style's parts: the boards are listed when the style has them, otherwise the waist (the slab with its
        // flights and corner steps). Landings are listed for any style that can make a flat one.
        Fill(PartsAndValues(
            new("Boards", ["boards", "tread_thickness", "nosing", "riser_thickness", "material_treads", "material_risers"], "boards"),
            new("Waist", ["slab_thickness", "material_flights", "material_corner_steps"], Without: "boards"),
            new("Landings", ["material_landings", "curved_landings"]),
            new("Plan", ["shows_arrow", "shows_numbers"]),
            new("Comfort", ["comfort_rule", "comfort_lowest", "comfort_highest"])));
    }

    /// <summary>The parts of a stair, by the names that OPO gives them. A stair without boards has no treads or risers.</summary>
    private static readonly string[] StairParts = ["Treads", "Risers", "Flights", "Corner steps", "Landings"];

    /// <summary>The style with the material of one part. An empty name takes the material away.</summary>
    private static StairStyle WithMaterial(StairStyle style, string part, string material)
    {
        Dictionary<string, string> materials = style.PartMaterials?.ToDictionary(p => p.Key, p => p.Value) ?? new Dictionary<string, string>();
        if (material.Length == 0)
        {
            materials.Remove(part);
        }
        else
        {
            materials[part] = material;
        }
        return style with { PartMaterials = materials.Count == 0 ? null : materials };
    }

    /// <summary>A size of the boards. Without boards it shows what they would start with, and typing one makes them.</summary>
    private void AddBoard(string key, string label, Func<StairBoards, double> read, Func<StairBoards, double, StairBoards> write) =>
        AddLength(key, label, s => read(s.Boards ?? StairBoards.Starting), (s, v) => s with { Boards = write(s.Boards ?? StairBoards.Starting, v) });
}
