using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Gives a column, beam, railing or curtain wall a new point picked in the model: the insertion point of a column, or the
/// start or the end of the others. It is the Point button of the Location group in the properties.
/// </summary>
public abstract class SetPointCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <summary>Whether the user can choose between the start and the end.</summary>
    private protected virtual bool HasEnds => true;

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (ObjectPicking.One(doc, Kind) is not { } id || Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        bool isEnd = false;
        using GetPoint get = new();
        int end = 0;
        while (true)
        {
            get.ClearCommandOptions();
            end = HasEnds ? get.AddOption(isEnd ? "Start" : "End") : 0;
            get.SetCommandPrompt(HasEnds ? $"Pick the new {(isEnd ? "end" : "start")} point" : "Pick the new insertion point");
            GetResult result = get.Get();
            if (result == GetResult.Option && HasEnds && get.OptionIndex() == end)
            {
                isEnd = !isEnd;
                continue;
            }
            if (result != GetResult.Point)
            {
                return Result.Cancel;
            }
            break;
        }
        double[] to = model.Units.Metres(get.Point());
        if (Edit(model, id, isEnd, to) is not { } edit)
        {
            RhinoApp.WriteLine("This object has no such point.");
            return Result.Failure;
        }
        model.EditAsAction($"Pick a point of {Kind.Words().ToLowerInvariant()}", edit);
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>The change that gives the object the point. Null when it has no such point.</summary>
    private System.Text.Json.Nodes.JsonObject? Edit(DocumentModel model, Guid id, bool isEnd, double[] to)
    {
        string name = isEnd ? "end" : "start";
        Tracked? item = model.Get(id);
        return Kind switch
        {
            ObjectKind.Column or ObjectKind.Beam => Edits.MoveMemberEnd(id, name, to),
            ObjectKind.CurtainWall => Edits.MoveWallEnd(id, name, to, ObjectKind.CurtainWall),
            ObjectKind.Door or ObjectKind.Window or ObjectKind.Opening => Edits.MoveDoor(id, to),
            ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation => Edits.Change(Kind, [id], "position", new System.Text.Json.Nodes.JsonArray(to[0], to[1], to[2])),
            ObjectKind.Railing when item?.PathPoints is { Length: > 1 } points => Edits.MoveRailingPoint(id, isEnd ? points.Length - 1 : 0, to),
            _ => null,
        };
    }
}

/// <summary>Gives a column another insertion point.</summary>
[System.Runtime.InteropServices.Guid("3c3ca197-4cdd-4897-b03d-94cf41de2d01")]
public sealed class ColumnSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ColumnSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Column;

    private protected override bool HasEnds => false;
}

/// <summary>Gives a beam another start or end.</summary>
[System.Runtime.InteropServices.Guid("9da69a9d-8604-4071-9eff-766b1a688734")]
public sealed class BeamSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "BeamSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Beam;
}

/// <summary>Gives a railing another start or end.</summary>
[System.Runtime.InteropServices.Guid("39613dc1-4095-458d-9392-ddaf8425edf1")]
public sealed class RailingSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RailingSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Railing;
}

/// <summary>Gives a curtain wall another start or end.</summary>
[System.Runtime.InteropServices.Guid("bd3e315f-a803-46ef-90f1-34b7f60974fb")]
public sealed class CurtainWallSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurtainWallSetPoint";

    private protected override ObjectKind Kind => ObjectKind.CurtainWall;
}

/// <summary>Gives a door another position along its wall, or another wall.</summary>
[System.Runtime.InteropServices.Guid("5a2c8e41-93b7-4f06-b1d8-6e07c3a9d412")]
public sealed class DoorSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "DoorSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Door;

    private protected override bool HasEnds => false;
}

/// <summary>Gives a window another position along its wall, or another wall.</summary>
[System.Runtime.InteropServices.Guid("c19e7a53-2d68-4b8f-a540-9f31e6b2d703")]
public sealed class WindowSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "WindowSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Window;

    private protected override bool HasEnds => false;
}

/// <summary>Gives an opening another position along its wall, or another wall.</summary>
[System.Runtime.InteropServices.Guid("e84b3d96-61a0-4c27-8f5e-0d7a2b9c1e04")]
public sealed class OpeningSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "OpeningSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Opening;

    private protected override bool HasEnds => false;
}

/// <summary>Gives a piece of furniture another position.</summary>
[System.Runtime.InteropServices.Guid("e4f1b6a2-7c53-4d98-a1e0-52b9c3d7f801")]
public sealed class FurnitureSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "FurnitureSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Furniture;

    private protected override bool HasEnds => false;
}

/// <summary>Gives an element another position.</summary>
[System.Runtime.InteropServices.Guid("0b7d9c35-18ea-4f6b-8d24-7e61a9f3c502")]
public sealed class ElementSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ElementSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Element;

    private protected override bool HasEnds => false;
}

/// <summary>Gives an annotation another position.</summary>
[System.Runtime.InteropServices.Guid("9a2e4d70-c3b8-45f1-b6a7-3d80e5c1f203")]
public sealed class AnnotationSetPointCommand : SetPointCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "AnnotationSetPoint";

    private protected override ObjectKind Kind => ObjectKind.Annotation;

    private protected override bool HasEnds => false;
}
