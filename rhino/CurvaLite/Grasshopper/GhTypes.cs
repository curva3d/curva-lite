using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CurvaLite.Gh;

/// <summary>A piece of geometry that a definition makes, and where it shows.</summary>
internal sealed record GhPiece(string Name, bool Model, bool Plan, bool Preview);

/// <summary>An input of a definition. <c>Kind</c> is slider, toggle, number, integer or list; <c>Editable</c> is definition, object or style.</summary>
internal sealed record GhInput(string Name, string Kind, string Editable, JsonNode Default)
{
    /// <summary>The value of the style where it differs from the file's.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonNode? Value { get; init; }

    /// <summary>The lowest value of a slider.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Min { get; init; }

    /// <summary>The highest value of a slider.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Max { get; init; }

    /// <summary>The names of the items of a value list.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Items { get; init; }

    [JsonIgnore]
    public bool IsList => Kind == "list";

    [JsonIgnore]
    public bool IsFlag => Kind == "toggle";

    /// <summary>The value of the style.</summary>
    [JsonIgnore]
    public JsonNode OfStyle => Value ?? Default;
}

/// <summary>A number that a definition gives back. The properties of an object show it where <c>Shown</c> is true.</summary>
internal sealed record GhOutput(string Name, bool Shown);

/// <summary>The part of a style that comes from a Grasshopper file, as the core keeps it.</summary>
internal sealed record GhStyle(string FileName, string File, GhPiece[] Pieces, GhInput[] Inputs, GhOutput[] Outputs)
{
    public byte[] Bytes() => Convert.FromBase64String(File);
}

/// <summary>How to run the definition for one object: the same key for the same file and values.</summary>
internal sealed record GhRun(string Key, Dictionary<string, JsonNode> Values);
