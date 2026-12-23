using System.Globalization;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the curtain wall styles.</summary>
internal sealed class CurtainWallsDialog : ValuesWindow<CurtainWallStyle>
{
    private readonly RhinoDoc doc;
    private readonly TableLayout styleInputs = new() { Spacing = new Eto.Drawing.Size(8, 4) };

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
        AddToggle("mullion_caps", "Caps on mullions", s => s.MullionCaps, (s, v) => s with { MullionCaps = v });
        AddToggle("transom_caps", "Caps on transoms", s => s.TransomCaps, (s, v) => s with { TransomCaps = v });
        AddLength("cap_depth", "Cap depth", s => s.CapDepth, (s, v) => s with { CapDepth = v });
        AddLength("glass_thickness", "Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v });
        AddLength("glass_gap", "Gap behind glass", s => s.GlassGap, (s, v) => s with { GlassGap = v });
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
        AddControl("gh_inputs", "", styleInputs, _ => { });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <summary>A size of the supports. Without them it shows what they would start with, and typing one makes them.</summary>
    private void AddSupport(string key, string label, Func<CurtainWallSupports, double> read, Func<CurtainWallSupports, double, CurtainWallSupports> write) =>
        AddLength(key, label, s => read(s.Supports ?? CurtainWallSupports.Starting), (s, v) => s with { Supports = write(s.Supports ?? CurtainWallSupports.Starting, v) });

    private static readonly ProfileChoice[] Splits =
    [
        new("none", "No split", []), new("stacked", "Parts one above the other", []), new("beside", "Parts side by side", []),
    ];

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
        // A style of Grasshopper hides most rows; another style has them again.
        ShowAll();
        base.ShowParts();
        Show("cap_depth", "Cap depth", Chosen is { MullionCaps: true } or { TransomCaps: true });
    }

    /// <summary>The inputs that a Grasshopper style sets for all its objects, with what their controls show, for tests.</summary>
    internal Dictionary<string, Control> StyleInputs { get; } = [];

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        styleInputs.Rows.Clear();
        StyleInputs.Clear();
        if (Chosen?.Grasshopper is not { } gh)
        {
            Show("gh_inputs", "", false);
            return;
        }
        // Members and glass are those of the definition. The height stays where the definition is told it.
        HideAllBut(gh.Height is null ? ["gh_inputs"] : ["gh_inputs", "height"]);
        Gh.GhStyleDialogs.ShowInputs(styleInputs, StyleInputs, gh, (input, value) =>
        {
            if (!IsLoading && Chosen is { Grasshopper: { } now } current)
            {
                TryChange(current, current with { Grasshopper = now with { Inputs = [.. now.Inputs.Select(i => i.Name == input.Name ? i with { Value = value } : i)] } });
            }
        });
        Say($"Made from the Grasshopper file {gh.FileName}. Press Edit to change its other parameters.");
    }
}
