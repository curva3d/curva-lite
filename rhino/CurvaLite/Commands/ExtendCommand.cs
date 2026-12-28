using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Makes walls, columns or curtain walls reach the slabs above or below them, and follow them. The <c>Unextend</c> option lets
/// go again.
/// </summary>
public abstract class ExtendCommand : ModelCommand
{
    private const string Top = "Top", Bottom = "Bottom", Unextend = "Unextend", All = "All";

    private protected abstract ObjectKind Kind { get; }

    /// <summary>Whether it starts with the option <c>Unextend</c>, as the button for that does.</summary>
    private protected virtual bool StartsUnextending => false;

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] objects = ToolPicking.Objects(doc, $"Select {HomeLayers.Name(Kind).ToLowerInvariant()}", k => k == Kind);
        if (objects.Length == 0 || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        string? direction = StartsUnextending ? Unextend : Direction();
        if (direction is null)
        {
            return Result.Cancel;
        }
        if (direction == Unextend)
        {
            return Release(doc, model, objects);
        }
        string side = direction.ToLowerInvariant();
        Reached? reached = Pick(doc, model, "Select what they reach: slabs, surfaces or solids", false, side);
        if (reached is null)
        {
            return Result.Cancel;
        }
        model.Edit(ToolEdits.Extend(objects, side, reached.Slabs, reached.Faces));
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>Ask for the direction. Enter takes <c>Top</c>.</summary>
    private static string? Direction()
    {
        using GetOption get = new();
        get.SetCommandPrompt("Extend to what is above or below");
        get.AcceptNothing(true);
        get.AddOption(Top);
        get.AddOption(Bottom);
        get.AddOption(Unextend);
        return get.Get() switch
        {
            GetResult.Nothing => Top,
            GetResult.Option => get.Option()!.EnglishName,
            _ => null,
        };
    }

    private Result Release(RhinoDoc doc, DocumentModel model, Guid[] objects)
    {
        Reached? reached = Pick(doc, model, "Select what to let go of, or All", true, "top");
        if (reached is null)
        {
            return Result.Cancel;
        }
        model.Edit(ToolEdits.Unextend(objects, reached.Everything ? null : reached.Picked));
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>What the user picked: slabs, and the level faces of plain surfaces and solids.</summary>
    private sealed record Reached(Guid[] Picked, Guid[] Slabs, ReachFace[] Faces, bool Everything);

    /// <summary>Let the user pick what is reached. Null when the user stops or nothing can be reached.</summary>
    private static Reached? Pick(RhinoDoc doc, DocumentModel model, string prompt, bool orAll, string side)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.AnyObject, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.EnablePreSelect(false, true);
        if (orAll)
        {
            get.AddOption(All);
        }
        GetResult result = get.GetMultiple(1, 0);
        if (orAll && result == GetResult.Option)
        {
            return new Reached([], [], [], true);
        }
        if (result != GetResult.Object)
        {
            return null;
        }
        RhinoObject[] items = [.. get.Objects().Select(o => o.Object()).OfType<RhinoObject>()];
        doc.Objects.UnselectAll();
        Guid[] slabs = [.. items.Where(o => ObjectRecord.Read(o)?.Kind is ObjectKind.Slab or ObjectKind.Stair).Select(o => o.Id)];
        ReachFace[] faces = [.. items.Where(ReachFaces.IsPlain).SelectMany(o => ReachFaces.Of(o, side, model.Units, doc.ModelAbsoluteTolerance))];
        Guid[] picked = orAll ? [.. items.Select(o => o.Id)] : [];
        if (!orAll && slabs.Length + faces.Length == 0)
        {
            bool isOurs = items.Any(o => ObjectRecord.Read(o) is not null);
            RhinoApp.WriteLine(isOurs
                ? "Only slabs, stairs, surfaces and solids can be reached. Walls and roofs cannot be reached yet."
                : "There is no level face to reach. Faces that slope or are curved cannot be reached yet.");
            return null;
        }
        if (!orAll && faces.Length == 0 && items.Any(ReachFaces.IsPlain))
        {
            RhinoApp.WriteLine("The surfaces have no level face that way, so only the slabs are reached.");
        }
        return new Reached(picked, slabs, faces, false);
    }
}

/// <summary>Extends walls.</summary>
[System.Runtime.InteropServices.Guid("8db70c74-4da8-4daa-88a9-297688165ab4")]
public sealed class WallExtendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "WallExtend";

    private protected override ObjectKind Kind => ObjectKind.Wall;
}

/// <summary>Lets go of the slabs that walls reach.</summary>
[System.Runtime.InteropServices.Guid("ae222c71-416d-4e94-a71f-c8725550d25d")]
public sealed class WallUnextendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "WallUnextend";

    private protected override ObjectKind Kind => ObjectKind.Wall;

    private protected override bool StartsUnextending => true;
}

/// <summary>Extends columns.</summary>
[System.Runtime.InteropServices.Guid("3fbabf04-c338-42a1-ac0b-1054b7de2124")]
public sealed class ColumnExtendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ColumnExtend";

    private protected override ObjectKind Kind => ObjectKind.Column;
}

/// <summary>Lets go of the slabs that columns reach.</summary>
[System.Runtime.InteropServices.Guid("8ccb3879-cb08-4493-8085-e48172b509ac")]
public sealed class ColumnUnextendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ColumnUnextend";

    private protected override ObjectKind Kind => ObjectKind.Column;

    private protected override bool StartsUnextending => true;
}

/// <summary>Extends curtain walls.</summary>
[System.Runtime.InteropServices.Guid("b3967df5-e91e-48af-97a4-a46a8678e73e")]
public sealed class CurtainWallExtendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurtainWallExtend";

    private protected override ObjectKind Kind => ObjectKind.CurtainWall;
}

/// <summary>Lets go of the slabs that curtain walls reach.</summary>
[System.Runtime.InteropServices.Guid("c1d3a5e7-7a2b-4c19-9e0f-5b6a7d8e9f01")]
public sealed class CurtainWallUnextendCommand : ExtendCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurtainWallUnextend";

    private protected override ObjectKind Kind => ObjectKind.CurtainWall;

    private protected override bool StartsUnextending => true;
}
