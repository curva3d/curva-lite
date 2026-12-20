using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>Texts in blocks and drawings.</summary>
internal static class LevelText
{
    /// <param name="text">The text.</param>
    /// <param name="plane">Where it lies.</param>
    /// <param name="height">The height of its letters, in the document's unit.</param>
    /// <param name="place">Which part of it is on the origin of the plane.</param>
    /// <param name="font">The name of its font, or null for Arial. Rhino takes another when the computer has none of that name.</param>
    public static TextEntity Make(
        string text, Plane plane, double height, TextJustification place = TextJustification.MiddleCenter, string? font = null) => new()
    {
        Plane = plane,
        PlainText = text,
        Font = new Font(string.IsNullOrWhiteSpace(font) ? "Arial" : font),
        Justification = place,
        TextHeight = height,
        // A template can enlarge all texts. This one belongs with the lines around it.
        DimensionScale = 1,
    };
}
