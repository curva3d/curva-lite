namespace CurvaLite.Clashes;

/// <summary>What one side of a clash test checks: all objects, or those picked, each narrowed by its filters.</summary>
/// <remarks>An empty filter list means no filter. Between the three lists an object must match all of them.</remarks>
internal sealed record ClashSet
{
    /// <summary>True for All objects, false for Manual selection.</summary>
    public bool AllObjects { get; init; } = true;

    /// <summary>The objects picked by hand. Used only when AllObjects is false.</summary>
    public List<Guid> Picked { get; init; } = [];

    /// <summary>The kinds of object that are kept, such as "Wall". Plain Rhino solids are "Solid".</summary>
    public List<string> Types { get; init; } = [];

    /// <summary>The layers that are kept, by their full name.</summary>
    public List<string> Layers { get; init; } = [];

    /// <summary>The levels that are kept, as the objects store them.</summary>
    public List<string> Levels { get; init; } = [];
}

/// <summary>A clash test: two sets of objects, the kinds of clash to look for, and whether it runs.</summary>
internal sealed record ClashTest
{
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Its name, as the user sees it.</summary>
    public string Name { get; init; } = "Clash test";

    /// <summary>A note for the user. The check does not read it.</summary>
    public string Description { get; init; } = "";

    /// <summary>Look for objects that overlap.</summary>
    public bool Hard { get; init; } = true;

    /// <summary>Only overlaps with a volume above this are shown. In cubic model units.</summary>
    public double Tolerance { get; init; }

    /// <summary>Look for objects that come closer than the clearance.</summary>
    public bool Soft { get; init; }

    /// <summary>Objects closer than this distance are shown. In model units.</summary>
    public double Clearance { get; init; }

    public ClashSet A { get; init; } = new();

    public ClashSet B { get; init; } = new();

    /// <summary>Whether the test follows the model. A new test is paused.</summary>
    public bool Running { get; init; }

    /// <summary>Whether the panel lists it. Removing it from the panel does not delete it.</summary>
    public bool InPanel { get; init; } = true;

    /// <summary>What is wrong with the settings, for the user, or null when the test can run.</summary>
    public string? Problem()
    {
        if (!Hard && !Soft)
        {
            return "Turn on hard clash or soft clash.";
        }
        if (Tolerance < 0 || Clearance < 0)
        {
            return "Tolerance and clearance cannot be below zero.";
        }
        if (!A.AllObjects && A.Picked.Count == 0)
        {
            return "Pick objects for set A, or choose All objects.";
        }
        if (!B.AllObjects && B.Picked.Count == 0)
        {
            return "Pick objects for set B, or choose All objects.";
        }
        return null;
    }
}
