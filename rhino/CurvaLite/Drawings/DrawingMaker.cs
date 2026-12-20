using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Drawings;

/// <summary>A drawing that is ready to be written: its record, its lines and how far its zero moved.</summary>
internal sealed record MadeDrawing(JsonElement Record, DrawnPart[] Parts, Vector3d Shift);

/// <summary>Makes drawings and changes them. All of it can be stopped until something is written.</summary>
internal static class DrawingMaker
{
    /// <summary>The settings that only concern what is around the lines.</summary>
    private static readonly string[] Outside = ["title", "name", "description", "show_boundary", "auto_update"];

    private static bool isMaking;

    /// <summary>The drawings of a document, also hidden and locked ones.</summary>
    public static PlacedDrawing[] All(RhinoDoc doc) => [.. doc.Objects.GetObjectList(new ObjectEnumeratorSettings
    {
        ObjectTypeFilter = ObjectType.InstanceReference,
        HiddenObjects = true,
        LockedObjects = true,
        ReferenceObjects = false,
    }).Select(PlacedDrawing.Of).OfType<PlacedDrawing>()];

    /// <summary>Make a drawing from the model as it is now. Null when the user pressed Esc.</summary>
    /// <exception cref="CoreException">It cannot be made, for instance without its level.</exception>
    public static MadeDrawing? Make(RhinoDoc doc, PlacedDrawing? old, JsonObject? edit) =>
        Make(doc, [(old, edit)]) is [var made] ? made : null;

    /// <summary>The same for several: all or, after Esc, none.</summary>
    /// <exception cref="CoreException">One cannot be made.</exception>
    public static MadeDrawing[]? Make(RhinoDoc doc, IReadOnlyList<(PlacedDrawing? Old, JsonObject? Edit)> wanted)
    {
        if (isMaking)
        {
            throw new CoreException("Curva Lite is still making another drawing. Wait for it, or press Esc.");
        }
        isMaking = true;
        try
        {
            DrawingObject[] objects = DrawingSources.Of(doc);
            List<(DrawingPlan Plan, Func<CancellationToken, DrawnPart[]?>? Lines, DrawnPart[]? Parts)> jobs = [];
            foreach ((PlacedDrawing? old, JsonObject? edit) in wanted)
            {
                DrawingPlan plan = Ask(doc, old, edit, objects, true);
                // The core draws an opening elevation itself, so it needs nothing of the model.
                if (plan.Elevation is { } elevation)
                {
                    jobs.Add((plan, null, ElevationParts.Make(doc, elevation)));
                    continue;
                }
                if (plan.View is not { } view || plan.Content is not { } content)
                {
                    throw new CoreException(plan.Lost ?? "The drawing cannot be made.");
                }
                jobs.Add((plan, view.Pieces.Length > 1 ? new PiecesLinework(doc, view, content).Make : new Linework(doc, view, content).Make, null));
            }
            double unit = Units.Of(doc).Scale;
            List<MadeDrawing> made = [];
            foreach ((DrawingPlan plan, Func<CancellationToken, DrawnPart[]?>? lines, DrawnPart[]? ready) in jobs)
            {
                if ((ready ?? Run(doc, lines!)) is not { } parts)
                {
                    RhinoApp.WriteLine("Stopped. Nothing has changed.");
                    return null;
                }
                double scale = plan.Drawing.GetProperty("settings").TryGetProperty("scale", out JsonElement sized) ? sized.GetDouble() : 1;
                made.Add(new MadeDrawing(plan.Drawing, Scaled(parts, scale), new Vector3d(plan.Shift[0], plan.Shift[1], 0) * unit * scale));
            }
            return [.. made];
        }
        finally
        {
            isMaking = false;
        }
    }

    /// <summary>The parts shown this many times larger about the zero of the drawing.</summary>
    private static DrawnPart[] Scaled(DrawnPart[] parts, double scale)
    {
        if (scale == 1)
        {
            return parts;
        }
        Transform larger = Transform.Scale(Point3d.Origin, scale);
        foreach (DrawnPart part in parts)
        {
            part.Geometry.Transform(larger);
            (part.Geometry as Hatch)?.ScalePattern(larger);
        }
        return parts;
    }

    /// <summary>Write a drawing that was made again in the place of the old one.</summary>
    public static void Write(RhinoDoc doc, PlacedDrawing old, MadeDrawing made)
    {
        // Rhino stays alive while a drawing is made, so the old one can have gone in the meantime.
        if (PlacedDrawing.Find(doc, old.Block.Id) is not { } now || now.Block.RuntimeSerialNumber != old.Block.RuntimeSerialNumber)
        {
            throw new CoreException("The drawing was changed while it was made again. Update it once more.");
        }
        DrawingBlocks.Replace(doc, now, made.Record, made.Parts, now.Place * Transform.Translation(made.Shift));
    }

    /// <summary>Change a setting of drawings as one undo step. False when the user pressed Esc.</summary>
    /// <exception cref="CoreException">The change is not possible. Nothing has changed.</exception>
    public static bool Change(RhinoDoc doc, IReadOnlyList<PlacedDrawing> drawings, string setting, JsonNode? value)
    {
        JsonObject edit = DrawingEdits.Change(setting, value);
        MadeDrawing[]? made = Outside.Contains(setting)
            ? [.. drawings.Select(d => new MadeDrawing(Ask(doc, d, edit, null, false).Drawing, DrawingBlocks.Parts(doc, d), Vector3d.Zero))]
            : Make(doc, [.. drawings.Select(d => ((PlacedDrawing?)d, (JsonObject?)edit))]);
        if (made is null)
        {
            return false;
        }
        uint record = doc.BeginUndoRecord("Change drawing");
        try
        {
            foreach ((PlacedDrawing old, MadeDrawing now) in drawings.Zip(made))
            {
                Write(doc, old, now);
            }
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
        doc.Views.Redraw();
        return true;
    }

    /// <summary>What the user must know about a drawing: that it is out of date, or cannot be updated. Else null.</summary>
    public static string? Note(RhinoDoc doc, PlacedDrawing drawing, DrawingObject[] objects)
    {
        DrawingPlan plan = Ask(doc, drawing, null, objects, false);
        return plan.Lost ?? (plan.Content is { IsCurrent: true } || plan.Elevation is { IsCurrent: true } ? null
            : "Out of date: the model changed since this drawing was made. UpdateDrawings makes it again.");
    }

    /// <summary>Why a drawing cannot be updated, or null when it can.</summary>
    public static string? Lost(RhinoDoc doc, PlacedDrawing drawing) => Ask(doc, drawing, null, null, false).Lost;

    /// <summary>Put the parts of a drawing on the layer of its block again.</summary>
    public static void FollowLayer(RhinoDoc doc, PlacedDrawing drawing)
    {
        JsonElement record = Ask(doc, drawing, null, null, false).Drawing;
        DrawingBlocks.Replace(doc, drawing, record, DrawingBlocks.Parts(doc, drawing), drawing.Place);
    }

    private static DrawingPlan Ask(RhinoDoc doc, PlacedDrawing? old, JsonObject? edit, DrawingObject[]? objects, bool make) =>
        Models.For(doc).Core.Drawing(LevelStore.Of(doc).List, old?.Record.Text, old?.Factor ?? 1, edit, objects, make);

    /// <summary>Do long work while Rhino still draws and listens, so that Esc can stop it.</summary>
    private static T? Run<T>(RhinoDoc doc, Func<CancellationToken, T?> work)
        where T : class
    {
        using GetCancel get = new();
        CancellationToken stop = get.Token;
        Task<T?> task = Task.Run(() => work(stop));
        Result result = get.Wait(task, doc);
        // After Esc, Rhino does not wait for the end, but the work still uses the copies.
        T? made = task.GetAwaiter().GetResult();
        return result == Result.Success ? made : null;
    }
}
