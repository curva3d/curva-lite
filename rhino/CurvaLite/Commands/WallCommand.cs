using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Commands;

/// <summary>Draws straight walls, each from the end of the last one, or makes them from curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a01")]
public sealed class WallCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Wall";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        JsonObject settings = SettingField.Starting(ObjectKind.Wall);
        DocumentModel model;
        try
        {
            model = Models.For(doc);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
        using SettingsForm? form = SettingsForm.Open(doc, ObjectKind.Wall, settings, mode == RunMode.Interactive);
        using PreviewConduit preview = new(doc);
        // Walls that are drawn stay, also when the command is cancelled.
        while (Ask("Start of wall", null, settings, form, preview, doc) is { } start)
        {
            double level = planeHeight;
            while (Ask("Next point", (start, level), settings, form, preview, doc) is { } end)
            {
                if (Add(model, start, end, OnPlane(settings, level, model.Units)))
                {
                    start = end;
                }
            }
            if (isCancelled)
            {
                break;
            }
        }
        isCancelled = false;
        if (fromCurves)
        {
            fromCurves = false;
            new WallsFromCurves(model, settings, form, preview).Run();
        }
        return Result.Success;
    }

    private bool isCancelled;

    /// <summary>Whether the user chose to make walls from curves instead of drawing them.</summary>
    private bool fromCurves;

    /// <summary>The height of the construction plane of the last point.</summary>
    private double planeHeight;

    /// <summary>The elevation that the user sets is measured from the construction plane where a run starts.</summary>
    internal static JsonObject OnPlane(JsonObject settings, double level, Units units)
    {
        JsonObject placed = settings.DeepClone().AsObject();
        placed["elevation"] = settings["elevation"]!.GetValue<double>() + (level / units.Scale);
        return placed;
    }

    private static bool Add(DocumentModel model, Point3d start, Point3d end, JsonObject settings)
    {
        Units units = model.Units;
        try
        {
            model.Edit(Edits.AddWall(Guid.NewGuid(), units.Metres(start), units.Metres(end), settings));
            model.Doc.Views.Redraw();
            return true;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return false;
        }
    }

    /// <summary>Ask for a point, and show the wall to it.</summary>
    private Point3d? Ask(
        string prompt, (Point3d Point, double Level)? start, JsonObject settings, SettingsForm? form, PreviewConduit preview, RhinoDoc doc)
    {
        Guid id = Guid.NewGuid();
        while (true)
        {
            using PreviewGetPoint get = new(prompt, preview, (conduit, to, _) =>
            {
                if (start is { } from)
                {
                    Units units = Units.Of(doc);
                    conduit.Show(
                        Edits.AddWall(id, units.Metres(from.Point), units.Metres(to), OnPlane(settings, from.Level, units)), id);
                }
            });
            get.AcceptNothing(true);
            Dictionary<int, SettingField> options = get.AddSettings(ObjectKind.Wall, settings, doc);
            int curves = -1;
            if (start is { } from)
            {
                get.SetBasePoint(from.Point, true);
            }
            else
            {
                curves = get.AddOption("FromCurves");
            }
            GetResult result = get.Get();
            preview.Clear();
            switch (result)
            {
                case GetResult.Point:
                    planeHeight = get.PlaneHeight(doc);
                    return get.Point();
                case GetResult.Option when get.OptionIndex() == curves:
                    fromCurves = true;
                    return null;
                case GetResult.Option:
                    SettingPrompt.Ask(options[get.OptionIndex()], settings, doc);
                    form?.Refresh();
                    continue;
                default:
                    isCancelled = result != GetResult.Nothing;
                    return null;
            }
        }
    }
}