using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>A kind of value that a field can hold.</summary>
/// <param name="Kind">The name the core uses, such as <c>length</c>.</param>
/// <param name="Label">The name the user sees.</param>
/// <param name="Unit">Whether its values follow the units of the file.</param>
internal sealed record FieldKindInfo(string Kind, string Label, bool Unit);

/// <summary>A field, as it is saved in the file or in a style.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Category">The heading below which it shows.</param>
/// <param name="Kind">Its kind of value, as the core names it.</param>
/// <param name="Description">A note, shown as a tooltip.</param>
/// <param name="Objects">The kinds of object that have it. Empty means all.</param>
/// <param name="Layers">The layers on which objects have it. Empty means all.</param>
internal sealed record FieldDefinition(string Name, string Category, string Kind, string Description, string[] Objects, string[] Layers);

/// <summary>A line of the Properties panel or the window of the file's fields. Values are in the units of the file, and null when there is none.</summary>
/// <param name="Own">The value the object has of it itself.</param>
/// <param name="Shown">The value the object shows: its own, else its style's, else the file's.</param>
/// <param name="Uses">How many objects have a value of their own. Only for the fields of the file.</param>
/// <param name="StyleUses">How many styles hold a value of it. Only for the fields of the file.</param>
internal sealed record FieldLine(
    string Name, string Category, string Kind, string Description, string[] Objects, string[] Layers, JsonNode? Own, JsonNode? Shown, int Uses = 0, int StyleUses = 0)
{
    public FieldDefinition Definition => new(Name, Category, Kind, Description, Objects, Layers);
}

/// <summary>The own fields of the file, and of one object when one was asked for.</summary>
/// <param name="Document">The fields of the file, with their starting values.</param>
/// <param name="Object">The fields that fit one object, with the values it shows; null when no object was asked for.</param>
/// <param name="Kinds">Every kind of value, in the order the user sees them.</param>
/// <param name="Objects">The kinds of object that fields can be limited to.</param>
internal sealed record FieldAnswer(FieldLine[] Document, FieldLine[]? Object, FieldKindInfo[] Kinds, string[] Objects);
