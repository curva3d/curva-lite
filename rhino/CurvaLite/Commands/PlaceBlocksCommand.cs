using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// What furniture, elements and annotations do the same: a click for the place of a block and one to turn it. They differ
/// in the kind and the layer only.
/// </summary>
public abstract class PlaceBlocksCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <inheritdoc/>
    public override string EnglishName => Kind.ToString();

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            using ObjectPrompt ask = new(doc, Kind, mode);
            if (!HasStyle(ask))
            {
                return Result.Cancel;
            }
            while (Place(ask) is { } made)
            {
                ask.Make(made);
            }
            return Result.Success;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    /// <summary>
    /// A new file has no styles: this one asks for a block and makes the first style from it. A style that was taken away
    /// is replaced by the first that is left.
    /// </summary>
    private bool HasStyle(ObjectPrompt ask)
    {
        IReadOnlyList<IStyle> styles = ask.Model.StylesOf(Kind).Styles;
        if (styles.Count == 0)
        {
            if (AskBlock(ask.Model.Doc, Kind) is not { } block)
            {
                return false;
            }
            FurnitureStyle first = BlockLibrary.StyleOf(ask.Model.Doc, Kind, block, block);
            if (!ask.Make(Edits.AddStyle(first, Kind)))
            {
                return false;
            }
            ask.Settings["style"] = first.Name;
        }
        else if (!styles.Any(s => s.Name == ask.Settings["style"]?.GetValue<string>()))
        {
            ask.Settings["style"] = styles[0].Name;
        }
        return true;
    }

    /// <summary>Ask which block of the file is the first style, or for a file to bring in as one.</summary>
    internal static string? AskBlock(RhinoDoc doc, ObjectKind kind)
    {
        string[] names = BlockLibrary.Names(doc);
        using GetOption get = new();
        get.SetCommandPrompt($"Block for the first {kind.Words().ToLowerInvariant()} style. There is no style yet");
        Dictionary<int, string> options = names.ToDictionary(n => get.AddOption(SettingField.AsOption(n)));
        int file = get.AddOption("FromFile");
        get.AcceptNothing(false);
        if (get.Get() != GetResult.Option)
        {
            return null;
        }
        if (get.OptionIndex() != file)
        {
            return options[get.OptionIndex()];
        }
        using GetString path = new();
        path.SetCommandPrompt("File to bring in as a block");
        if (path.Get() != GetResult.String)
        {
            return null;
        }
        try
        {
            string? name = BlockLibrary.Import(doc, path.StringResult().Trim('"'));
            if (name is null)
            {
                RhinoApp.WriteLine("The file has nothing that can be a block.");
            }
            return name;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return null;
        }
    }

    /// <summary>Ask for everything one object needs. Nothing when the user is finished.</summary>
    private JsonObject? Place(ObjectPrompt ask)
    {
        Guid id = Guid.NewGuid();
        Units units = ask.Model.Units;
        // It stands on the construction plane, whatever the point was snapped to.
        JsonObject At(Point3d to, double level, double turn)
        {
            JsonObject settings = ask.Settings.DeepClone().AsObject();
            settings["rotation"] = settings["rotation"]!.GetValue<double>() + turn;
            return FurnitureEdits.Add(Kind, id, units.Metres(new Point3d(to.X, to.Y, level)), settings);
        }
        PointAnswer first = ask.Ask($"Place of {Kind.Words().ToLowerInvariant()}", null, false, (preview, to, level) => preview.Show(At(to, level, 0)));
        if (first.At is not { } place)
        {
            return null;
        }
        Point3d foot = new(place.X, place.Y, first.Level);
        PointAnswer way = ask.Ask(
            "Direction. Press Enter to leave it straight", foot, true, (preview, to, _) => preview.Show(At(foot, foot.Z, Angle(to - foot))));
        return way.IsCancelled ? null : At(foot, foot.Z, way.At is { } towards ? Angle(towards - foot) : 0);
    }

    private static double Angle(Vector3d way) => Math.Round(Math.Atan2(way.Y, way.X) * 180 / Math.PI, 9);
}
