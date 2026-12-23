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
        AddToggle("comfort_rule", "Comfort rule", s => s.ComfortRule, (s, v) => s with { ComfortRule = v });
        AddLength("comfort_lowest", "Lowest sum", s => s.ComfortLowest, (s, v) => s with { ComfortLowest = v });
        AddLength("comfort_highest", "Highest sum", s => s.ComfortHighest, (s, v) => s with { ComfortHighest = v });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <summary>A size of the boards. Without boards it shows what they would start with, and typing one makes them.</summary>
    private void AddBoard(string key, string label, Func<StairBoards, double> read, Func<StairBoards, double, StairBoards> write) =>
        AddLength(key, label, s => read(s.Boards ?? StairBoards.Starting), (s, v) => s with { Boards = write(s.Boards ?? StairBoards.Starting, v) });
}
