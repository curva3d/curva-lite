using System.Globalization;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the curtain wall styles.</summary>
internal sealed class CurtainWallsDialog : ValuesWindow<CurtainWallStyle>
{
    private readonly RhinoDoc doc;

    private static readonly ProfileChoice[] Members =
        [new(CurtainWallStyle.Mullions, "Mullions", []), new(CurtainWallStyle.Transoms, "Transoms", [])];

    public CurtainWallsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        this.doc = doc;
        AddLength("height", "Height", s => s.Height, (s, v) => s with { Height = v });
        AddLength("cell_width", "Width of cells, about", s => s.CellWidth, (s, v) => s with { CellWidth = v });
        AddLength("storey_height", "Storey height", s => s.StoreyHeight, (s, v) => s with { StoreyHeight = v });
        AddLength("spandrel_height", "Spandrel height", s => s.SpandrelHeight, (s, v) => s with { SpandrelHeight = v });
        AddLength("mullion_width", "Mullion width", s => s.MullionWidth, (s, v) => s with { MullionWidth = v });
        AddLength("mullion_depth", "Mullion depth", s => s.MullionDepth, (s, v) => s with { MullionDepth = v });
        AddLength("transom_width", "Transom width", s => s.TransomWidth, (s, v) => s with { TransomWidth = v });
        AddLength("transom_depth", "Transom depth", s => s.TransomDepth, (s, v) => s with { TransomDepth = v });
        AddChoice("through", "Run through", Members, s => s.Through, (s, key) => s with { Through = key });
        AddToggle("frame", "Frame round the edge", s => s.Frame?.On ?? true, (s, v) => Reframe(s, v, null, null));
        AddLength("frame_width", "Frame face width", s => Profile(s).Width, (s, v) => Reframe(s, null, v, null));
        AddLength("frame_depth", "Frame depth", s => Profile(s).Depth, (s, v) => Reframe(s, null, null, v));
        AddNumber("mullion_turn", "Turn of mullions, degrees", s => s.Turns?.Mullion ?? 0, (s, v) => s with { Turns = new CurtainWallTurns(v, s.Turns?.Transom ?? 0) });
        AddNumber("transom_turn", "Turn of transoms, degrees", s => s.Turns?.Transom ?? 0, (s, v) => s with { Turns = new CurtainWallTurns(s.Turns?.Mullion ?? 0, v) });
        AddToggle("mullion_caps", "Caps on mullions", s => s.MullionCaps, (s, v) => s with { MullionCaps = v });
        AddToggle("transom_caps", "Caps on transoms", s => s.TransomCaps, (s, v) => s with { TransomCaps = v });
        AddLength("cap_depth", "Cap depth", s => s.CapDepth, (s, v) => s with { CapDepth = v });
        AddLength("glass_thickness", "Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v });
        AddLength("glass_gap", "Gap behind glass", s => s.GlassGap, (s, v) => s with { GlassGap = v });
        AddChoice("across", "Cells across", CurtainWallGridChoices.Across, s => CurtainWallGridChoices.Mode(Divide(s, true), "module"),
            (s, key) => Regrid(s, true, CurtainWallGridChoices.Chosen(key, Divide(s, true))));
        AddCount("across_number", "Cells across, number", s => Divide(s, true)?.Number ?? CurtainWallGridChoices.DefaultNumber,
            (s, v) => Regrid(s, true, CurtainWallGridChoices.Counted(v)));
        AddLength("across_size", "Width of cells across, about", s => Divide(s, true)?.Size ?? CurtainWallGridChoices.DefaultSize,
            (s, v) => Regrid(s, true, CurtainWallGridChoices.Sized(v, Divide(s, true))));
        AddChoice("across_from", "Cells across start from", CurtainWallGridChoices.Starts, s => Divide(s, true)?.From ?? "start",
            (s, key) => Regrid(s, true, CurtainWallGridChoices.Starting(key, Divide(s, true))));
        AddChoice("up", "Cells up", CurtainWallGridChoices.Up, s => CurtainWallGridChoices.Mode(Divide(s, false), "storeys"),
            (s, key) => Regrid(s, false, CurtainWallGridChoices.Chosen(key, Divide(s, false))));
        AddCount("up_number", "Cells up, number", s => Divide(s, false)?.Number ?? CurtainWallGridChoices.DefaultNumber,
            (s, v) => Regrid(s, false, CurtainWallGridChoices.Counted(v)));
        AddLength("up_size", "Height of cells up, about", s => Divide(s, false)?.Size ?? CurtainWallGridChoices.DefaultSize,
            (s, v) => Regrid(s, false, CurtainWallGridChoices.Sized(v, Divide(s, false))));
        AddChoice("up_from", "Cells up start from", CurtainWallGridChoices.Starts, s => Divide(s, false)?.From ?? "start",
            (s, key) => Regrid(s, false, CurtainWallGridChoices.Starting(key, Divide(s, false))));
        AddChoice("split", "Split into parts", Splits, s => s.Split is null ? "none" : s.Split.Stacked ? "stacked" : "beside", (s, key) => s with { Split = Resplit(s, key) });
        AddText("parts", "Parts, size and cell each", PartsText, WriteParts);
        AddToggle("supports", "Supports behind the panels", s => s.Supports is not null,
            (s, v) => s with { Supports = v ? s.Supports ?? CurtainWallSupports.Starting : null });
        AddSupport("support_spacing", "Support spacing, at most", p => p.Spacing, (p, v) => p with { Spacing = v });
        AddToggle("support_ends", "Supports at the ends", s => s.Supports?.Ends ?? false,
            (s, v) => s with { Supports = (s.Supports ?? CurtainWallSupports.Starting) with { Ends = v } });
        AddSupport("support_offset", "Support distance behind the line", p => p.Offset, (p, v) => p with { Offset = v });
        AddSupport("support_width", "Support width", p => p.Width, (p, v) => p with { Width = v });
        AddSupport("support_depth", "Support depth", p => p.Depth, (p, v) => p with { Depth = v });
        AddNumber("support_turn", "Support turn, degrees", s => (s.Supports ?? CurtainWallSupports.Starting).Turn,
            (s, v) => s with { Supports = (s.Supports ?? CurtainWallSupports.Starting) with { Turn = v } });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <summary>A size of the supports. Without them it shows what they would start with, and typing one makes them.</summary>
    private void AddSupport(string key, string label, Func<CurtainWallSupports, double> read, Func<CurtainWallSupports, double, CurtainWallSupports> write) =>
        AddLength(key, label, s => read(s.Supports ?? CurtainWallSupports.Starting), (s, v) => s with { Supports = write(s.Supports ?? CurtainWallSupports.Starting, v) });

    private static readonly ProfileChoice[] Splits =
    [
        new("none", "No split", []), new("stacked", "Parts one above the other", []), new("beside", "Parts side by side", []),
    ];

    private static CurtainWallDivide? Divide(CurtainWallStyle s, bool across) => across ? s.Grid?.Across : s.Grid?.Up;

    /// <summary>The profile the window shows for the frame: the one set, or the default of OPO.</summary>
    private static CurtainWallProfile Profile(CurtainWallStyle s) => s.Frame?.Sides ?? new CurtainWallProfile(DefaultFrameWidth, DefaultFrameDepth);

    private const double DefaultFrameWidth = 0.06, DefaultFrameDepth = 0.15;

    /// <summary>Sets the frame; a value left null keeps what the style has. Both profiles get the one value.</summary>
    private static CurtainWallStyle Reframe(CurtainWallStyle s, bool? on, double? width, double? depth)
    {
        CurtainWallProfile profile = Profile(s) with { Width = width ?? Profile(s).Width, Depth = depth ?? Profile(s).Depth };
        bool isOn = on ?? s.Frame?.On ?? true;
        return s with { Frame = new CurtainWallFrame(isOn, profile, profile) };
    }

    private static CurtainWallStyle Regrid(CurtainWallStyle s, bool across, CurtainWallDivide? divide) =>
        s with { Grid = CurtainWallGridChoices.Tidy(CurtainWallGridChoices.With(s.Grid, across, divide)) };

    /// <summary>The split when the user chooses how to split: two parts with the cells of the style, the first one a half.</summary>
    private static CurtainWallSplit? Resplit(CurtainWallStyle s, string key) => key == "none"
        ? null
        : new CurtainWallSplit(key == "stacked", s.Split?.Parts ?? [new(new(50, null), s.CellWidth), new(new(50, null), s.CellWidth)]);

    private string PartsText(CurtainWallStyle s) => s.Split is null ? "" : string.Join(
        "; ", s.Split.Parts.Select((p, i) =>
            $"{(i == s.Split.Parts.Length - 1 ? "rest" : p.Size.Percent is { } percent ? $"{percent.ToString("0.##", CultureInfo.CurrentCulture)}%" : SettingField.ShowExactly(p.Size.Length ?? 0, doc))}, {SettingField.ShowExactly(p.CellWidth, doc)}"));

    /// <summary>Parts as typed: "40%, 1.5 m; 3 m, 2 m; rest, 1 m". What cannot be read leaves the parts as they are.</summary>
    private CurtainWallStyle WriteParts(CurtainWallStyle s, string text)
    {
        if (s.Split is null)
        {
            return s;
        }
        List<CurtainWallPart> parts = [];
        foreach (string one in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] both = one.Split(',', StringSplitOptions.TrimEntries);
            if (both.Length != 2 || !SettingField.ReadLength(both[1], doc, out double cell))
            {
                return s;
            }
            if (both[0].Equals("rest", StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(new(new(50, null), cell));
            }
            else if (both[0].EndsWith('%') && double.TryParse(both[0].TrimEnd('%', ' '), NumberStyles.Float, CultureInfo.CurrentCulture, out double percent))
            {
                parts.Add(new(new(percent, null), cell));
            }
            else if (SettingField.ReadLength(both[0], doc, out double length))
            {
                parts.Add(new(new(null, length), cell));
            }
            else
            {
                return s;
            }
        }
        return s with { Split = s.Split with { Parts = [.. parts] } };
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        Show("cap_depth", "Cap depth", Chosen is { MullionCaps: true } or { TransomCaps: true });
    }
}
