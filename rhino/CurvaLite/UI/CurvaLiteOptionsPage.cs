using Eto.Forms;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The Curva Lite page in Rhino's options: the switches of the level marks and the scale symbol.</summary>
internal sealed class CurvaLiteOptionsPage : OptionsDialogPage
{
    private readonly CheckBox marks = new() { Text = "Show level marks in front, back, left and right views" };
    private readonly CheckBox scale = new() { Text = "Show the scale symbol in parallel views" };
    private TableLayout? layout;

    /// <summary>The page, titled as the plug-in.</summary>
    public CurvaLiteOptionsPage() : base("Curva Lite")
    {
    }

    /// <inheritdoc/>
    public override Control PageControl => layout ??= new TableLayout
    {
        Padding = 12,
        Rows =
        {
            marks,
            scale,
            new TableRow { ScaleHeight = true },
        },
    };

    /// <inheritdoc/>
    public override bool OnActivate(bool active)
    {
        if (active)
        {
            marks.Checked = ViewSwitches.LevelMarks;
            scale.Checked = ViewSwitches.ScaleSymbol;
        }
        return true;
    }

    /// <summary>Keeps the switches for the next start.</summary>
    public override bool OnApply()
    {
        ViewSwitches.LevelMarks = marks.Checked == true;
        ViewSwitches.ScaleSymbol = scale.Checked == true;
        return true;
    }
}
