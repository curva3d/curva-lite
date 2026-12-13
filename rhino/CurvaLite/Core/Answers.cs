using System.Text.Json;

namespace CurvaLite.Core;

/// <summary>Where an object stands, in metres: its block is placed here.</summary>
internal sealed record Frame(double[] Origin, double[] XAxis);

/// <summary>The points a user drags on a wall, in metres.</summary>
internal sealed record WallHandles(double[] Start, double[] End, double[] Top, double[] Bottom);

/// <summary>The middle of each side of an opening, in metres.</summary>
internal sealed record SideHandles(double[] Start, double[] End, double[] Top, double[] Bottom);

/// <summary>The points a user drags, in metres: a door has an opening side, and an opening has sides.</summary>
internal sealed record DoorHandles(double[] Point, double[]? OpeningSide, SideHandles? Sides);

/// <summary>A wall that changed. It is <c>Scale</c> times larger than its solid says.</summary>
internal sealed record ChangedWall(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, JsonElement Solid, string Material, double Length,
    WallHandles Handles);

/// <summary>One solid of a door.</summary>
internal sealed record DoorPart(JsonElement Body, string Material, string Part);

/// <summary>A door or an opening that changed. It is <c>Scale</c> times larger than its parts and outline say.</summary>
internal sealed record ChangedDoor(
    JsonElement Record, Frame Frame, bool ShapeChanged, double Scale, DoorPart[] Parts, double[][][] Outline,
    bool InWall, DoorHandles Handles, string[] NotShown);

/// <summary>Something the user must know about an object, such as why its shape could not be made.</summary>
internal sealed record Problem(Guid Id, string Message);

/// <summary>Everything an edit changed.</summary>
internal sealed record Changes(ChangedWall[] Walls, ChangedDoor[] Doors, Guid[] Removed, Problem[] Problems);

/// <summary>The light shape of an object for the live preview.</summary>
internal sealed record PreviewObject(Guid Id, Frame Frame, double[][][] Lines, double[][][] Details, double? Length);

/// <summary>What an edit would change.</summary>
internal sealed record Preview(PreviewObject[] Objects, Guid[] Removed);

/// <summary>A wall a door would snap into.</summary>
internal sealed record Snap(Guid Wall, double At, double Distance);