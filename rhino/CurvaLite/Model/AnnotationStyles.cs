using Rhino;

namespace CurvaLite;

/// <summary>What a style of tags or tables takes from a Rhino annotation style: the font and the height of the letters.</summary>
/// <param name="Font">The name of the font, or null when the annotation style has none.</param>
/// <param name="Height">The height of the letters in metres.</param>
internal sealed record AnnotationLook(string? Font, double Height)
{
    /// <summary>The names of the annotation styles of the document, for a list to choose from.</summary>
    public static string[] Names(RhinoDoc doc) => [.. doc.DimStyles.Where(d => !string.IsNullOrEmpty(d.Name)).Select(d => d.Name).Order()];

    /// <summary>The look of the annotation style with this name, or null when there is none, as when the file comes from elsewhere.</summary>
    public static AnnotationLook? Of(RhinoDoc doc, string? name)
    {
        if (string.IsNullOrEmpty(name) || doc.DimStyles.FindName(name) is not { } style || !(style.TextHeight > 0))
        {
            return null;
        }
        string? face = style.Font?.FaceName;
        return new AnnotationLook(string.IsNullOrWhiteSpace(face) ? null : face, style.TextHeight / Units.Of(doc).Scale);
    }
}
