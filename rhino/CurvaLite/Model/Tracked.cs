using CurvaLite.Core;

namespace CurvaLite;

/// <summary>What Curva Lite last wrote for an object, to compare with what Rhino has now.</summary>
internal sealed record Tracked(
    ObjectRecord Record,
    Frame Frame,
    double Length,
    WallHandles? WallHandles,
    DoorHandles? DoorHandles)
{
    /// <summary>The block definition it uses.</summary>
    public Guid Definition { get; init; }

    /// <summary>The text of the record on its block, which can be from before the file got another unit.</summary>
    public string? Saved { get; init; }

    /// <summary>The layer its parts are on.</summary>
    public int Layer { get; init; } = -1;

    public ObjectKind Kind => Record.Kind;

    public static Tracked From(ChangedWall w) =>
        new(ObjectRecord.From(ObjectKind.Wall, w.Record), w.Frame, w.Length, w.Handles, null);

    public static Tracked From(ChangedDoor d) =>
        new(ObjectRecord.From(ObjectKind.Door, d.Record), d.Frame, 0, null, d.Handles);
}