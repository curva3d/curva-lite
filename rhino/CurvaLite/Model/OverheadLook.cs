using System.Drawing;
using System.Text.Json;
using Rhino;

namespace CurvaLite;

/// <summary>How a file shows what is above the cut of a floor plan. It is one set for the whole file, as docs/behaviour/31 says.</summary>
/// <param name="Colour">The colour as a number, or null for that of each object.</param>
/// <param name="LineType">The name of the line type, or null for dashes of Curva Lite.</param>
/// <param name="PrintColour">The colour on paper as a number, or null for the one on the screen.</param>
/// <param name="PrintWidth">The width on paper in millimetres, or null for a thin line.</param>
internal sealed record OverheadLook(int? Colour = null, string? LineType = null, int? PrintColour = null, double? PrintWidth = null)
{
    private const string Entry = "Overhead";

    /// <summary>Rhino's line without dashes. It is in no table: its index is -1, as that of a name that is not found.</summary>
    public const string Continuous = "Continuous";

    public Color? OnScreen => Colour is { } number ? Color.FromArgb(number) : null;

    public Color? OnPaper => PrintColour is { } number ? Color.FromArgb(number) : OnScreen;

    public static OverheadLook Of(RhinoDoc doc)
    {
        try
        {
            return new DocumentText(doc, Entry).Value is { } text ? JsonSerializer.Deserialize<OverheadLook>(text) ?? new() : new();
        }
        catch (JsonException)
        {
            // Someone changed the text in the file. The plans then look as in a new one.
            return new();
        }
    }

    /// <summary>Save it as the other choices of the document page. Nothing is saved for what a new file has.</summary>
    public void Save(RhinoDoc doc)
    {
        if (this != Of(doc))
        {
            new DocumentText(doc, Entry).WriteUnrecorded(this == new OverheadLook() ? null : JsonSerializer.Serialize(this));
            doc.Views.Redraw();
        }
    }

    /// <summary>The index of the line type, or null without one that is there.</summary>
    public int? LineTypeIndex(RhinoDoc doc) => LineType switch
    {
        null => null,
        Continuous => -1,
        _ => doc.Linetypes.Find(LineType) is >= 0 and int index ? index : null,
    };

    /// <summary>The dashes and gaps of the line type in millimetres. Empty for a continuous line, and null without a line type that is there.</summary>
    public double[]? Pattern(RhinoDoc doc)
    {
        if (LineTypeIndex(doc) is not { } index)
        {
            return null;
        }
        if (index < 0)
        {
            return [];
        }
        Rhino.DocObjects.Linetype type = doc.Linetypes[index];
        double[] lengths = new double[type.SegmentCount];
        for (int i = 0; i < lengths.Length; i++)
        {
            type.GetSegment(i, out lengths[i], out bool _);
        }
        // Dashes need a gap after each of them.
        return lengths.Length >= 2 && lengths.Length % 2 == 0 && lengths.Sum() > 0 ? lengths : [];
    }
}
