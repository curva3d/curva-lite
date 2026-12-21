using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the styles of opening elevations.</summary>
internal sealed class ElevationsDialog : ValuesWindow<ElevationStyle>
{
    public ElevationsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        AddText("cut_colour", "Outside colour", s => s.CutColour, (s, v) => s with { CutColour = v.Trim() });
        AddNumber("cut_width", "Outside width (mm)", s => s.CutWidth, (s, v) => s with { CutWidth = v });
        AddText("beyond_colour", "Inside colour", s => s.BeyondColour, (s, v) => s with { BeyondColour = v.Trim() });
        AddNumber("beyond_width", "Inside width (mm)", s => s.BeyondWidth, (s, v) => s with { BeyondWidth = v });
        AddText("symbol_colour", "Opening sign colour", s => s.SymbolColour, (s, v) => s with { SymbolColour = v.Trim() });
        AddNumber("symbol_width", "Opening sign width (mm)", s => s.SymbolWidth, (s, v) => s with { SymbolWidth = v });
        AddText("dimension_colour", "Size lines colour", s => s.DimensionColour, (s, v) => s with { DimensionColour = v.Trim() });
        AddNumber("dimension_width", "Size lines width (mm)", s => s.DimensionWidth, (s, v) => s with { DimensionWidth = v });
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }
}
