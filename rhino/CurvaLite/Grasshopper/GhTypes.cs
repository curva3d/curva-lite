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

    /// <summary>The group of the file that it is in.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; init; }

    [JsonIgnore]
    public bool IsList => Kind == "list";

    [JsonIgnore]
    public bool IsFlag => Kind == "toggle";

    /// <summary>The value of the style.</summary>
    [JsonIgnore]
    public JsonNode OfStyle => Value ?? Default;

    /// <summary>
    /// Whether its name is one that the object fills by itself: the thickness and the height of its wall, and the side it opens to. No
    /// list of inputs shows it, as in VisualARQ.
    /// </summary>
    [JsonIgnore]
    public bool IsByName => Name is "%<this.host.thickness>%" or "%<this.host.height>%" or "%<this.openingSide>%";
}

/// <summary>A number that a definition gives back. The properties of an object show it where <c>Shown</c> is true.</summary>
internal sealed record GhOutput(string Name, bool Shown)
{
    /// <summary>The group of the file that it is in.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; init; }
}

/// <summary>The part of a style that comes from a Grasshopper file, as the core keeps it.</summary>
internal sealed record GhStyle(
    string FileName, string File, GhPiece[] Pieces, GhInput[] Inputs, GhOutput[] Outputs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonNode? Hole = null)
{
    /// <summary>The curve input that gets the path of an object that runs along one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; init; }

    /// <summary>The number input that gets the height of such an object.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Height { get; init; }

    /// <summary>The number input that gets the thickness of a wall.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Thickness { get; init; }

    /// <summary>The point input whose point is where an object is put, or null for the origin of the file.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InsertPoint { get; init; }

    /// <summary>The point inputs that the file has, for the wizard.</summary>
    [JsonIgnore]
    public string[] Points { get; init; } = [];

    /// <summary>The curve inputs that the file has, for the wizard. The style does not keep them.</summary>
    [JsonIgnore]
    public string[] Curves { get; init; } = [];

    public byte[] Bytes() => Convert.FromBase64String(File);

    /// <summary>The name of the output that was chosen as the hole, or null for the box around all parts.</summary>
    [JsonIgnore]
    public string? HoleOutput => (Hole as JsonObject)?["output"]?.GetValue<string>();

    /// <summary>The pieces that are parts of the object: all but the one chosen as the hole.</summary>
    [JsonIgnore]
    public IEnumerable<GhPiece> Parts => Pieces.Where(p => p.Name != HoleOutput);

    /// <summary>The inputs that a list of inputs shows.</summary>
    [JsonIgnore]
    public IEnumerable<GhInput> Listed => Inputs.Where(i => !i.IsByName && i.Name != Height && i.Name != Thickness);

    /// <summary>
    /// As a new door or window style starts: its numbers show in the Properties of each object, as VisualARQ shows them.
    /// </summary>
    public GhStyle ForHosted() => this with { Outputs = [.. Outputs.Select(o => o with { Shown = true })] };
}

/// <summary>The hole that Rhino got from the shape of a door or window: its width and height, and its corners where a curve cuts it.</summary>
internal sealed record GhHole(double[] Size, double[][]? Outline)
{
    /// <summary>Whether the core has this hole already.</summary>
    public bool Is(double[]? size, double[][]? outline) =>
        size is not null && Same(size, Size)
        && (outline is null ? Outline is null : Outline is not null && outline.Length == Outline.Length && outline.Zip(Outline).All(p => Same(p.First, p.Second)));

    private static bool Same(double[] a, double[] b) => a.Zip(b).All(p => Math.Abs(p.First - p.Second) <= 1e-6);
}

/// <summary>How to run the definition for one object: the same key for the same file and values.</summary>
/// <summary>
/// The curves are the points that each curve input gets, in metres. The lengths are the names of the values that are in metres too; the
/// definition gets all of them in the unit of the document.
/// </summary>
internal sealed record GhRun(string Key, Dictionary<string, JsonNode> Values)
{
    public Dictionary<string, double[][]>? Curves { get; init; }

    public string[]? Lengths { get; init; }

    /// <summary>The values and curves as a document gets them that has so many of its unit in a metre.</summary>
    public (Dictionary<string, JsonNode> Values, Dictionary<string, Rhino.Geometry.Point3d[]> Curves) In(double scale) =>
    (
        Values.ToDictionary(v => v.Key, v => Lengths?.Contains(v.Key) == true ? JsonValue.Create(v.Value.GetValue<double>() * scale)! : v.Value),
        (Curves ?? []).ToDictionary(c => c.Key, c => c.Value.Select(p => new Rhino.Geometry.Point3d(p[0], p[1], p[2]) * scale).ToArray())
    );

    /// <summary>Whether what the definition gets depends on the unit of the document.</summary>
    public bool HasLengths => Curves is { Count: > 0 } || Lengths is { Length: > 0 };
}
