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
        AddToggle("shows_arrow", "Arrow in plans", s => s.ShowsArrow, (s, v) => s with { ShowsArrow = v });
        AddToggle("shows_numbers", "Step numbers in plans", s => s.ShowsNumbers, (s, v) => s with { ShowsNumbers = v });
        AddToggle("comfort_rule", "Comfort rule", s => s.ComfortRule, (s, v) => s with { ComfortRule = v });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }
}
