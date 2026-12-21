using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The rows of the document page for what is above the cut of a floor plan.</summary>
internal sealed class OverheadRows
{
    private const string Own = "Dashes of Curva Lite";

    public CheckBox HasColour { get; } = new() { Text = "Colour for all" };

    public ColorPicker Colour { get; } = new() { AllowAlpha = false };

    public CheckBox HasPrintColour { get; } = new() { Text = "Print colour for all" };

    public ColorPicker PrintColour { get; } = new() { AllowAlpha = false };

    public DropDown LineType { get; } = new();

    /// <summary>Empty for the width that Curva Lite gives.</summary>
    public NumericStepper PrintWidth { get; } = new() { MinValue = 0, MaxValue = 10, DecimalPlaces = 2, Increment = 0.05 };

    public OverheadRows()
    {
        HasColour.CheckedChanged += (_, _) => Colour.Enabled = HasColour.Checked == true;
        HasPrintColour.CheckedChanged += (_, _) => PrintColour.Enabled = HasPrintColour.Checked == true;
    }

    public IEnumerable<TableRow> Rows()
    {
        yield return new TableRow(new Label { Text = "Above the cut of floor plans" });
        yield return new TableRow(HasColour, Colour);
        yield return new TableRow(new Label { Text = "Line type" }, LineType);
        yield return new TableRow(HasPrintColour, PrintColour);
        yield return new TableRow(new Label { Text = "Print width (mm)" }, PrintWidth);
    }

    public void Show(RhinoDoc doc)
    {
        OverheadLook look = OverheadLook.Of(doc);
        (HasColour.Checked, Colour.Value) = (look.Colour is not null, Seen(look.Colour));
        (HasPrintColour.Checked, PrintColour.Value) = (look.PrintColour is not null, Seen(look.PrintColour));
        (Colour.Enabled, PrintColour.Enabled) = (look.Colour is not null, look.PrintColour is not null);
        string[] names = [Own, OverheadLook.Continuous, .. doc.Linetypes.Where(t => !t.IsDeleted).Select(t => t.Name).Where(n => n != OverheadLook.Continuous)];
        LineType.DataStore = names;
        LineType.SelectedIndex = Math.Max(0, Array.IndexOf(names, look.LineType));
        PrintWidth.Value = look.PrintWidth ?? Drawings.DrawingBlocks.Weight(Drawings.PartKind.Above);
    }

    public void Save(RhinoDoc doc) => new OverheadLook(
        HasColour.Checked == true ? Number(Colour.Value) : null,
        LineType.SelectedIndex > 0 ? LineType.SelectedValue as string : null,
        HasPrintColour.Checked == true ? Number(PrintColour.Value) : null,
        PrintWidth.Value == Drawings.DrawingBlocks.Weight(Drawings.PartKind.Above) ? null : PrintWidth.Value).Save(doc);

    private static Color Seen(int? number) => number is { } argb ? Color.FromArgb(argb) : Colors.Black;

    private static int Number(Color colour) => colour.ToArgb();
}
