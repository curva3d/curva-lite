using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;

namespace CurvaLite.Commands;

/// <summary>What the user answered when asked for a point.</summary>
/// <param name="At">The point, or null without one.</param>
/// <param name="Level">The height of its construction plane.</param>
/// <param name="Axis">The level direction of the x axis of that plane.</param>
/// <param name="Option">The option that was chosen instead of a point, or null.</param>
/// <param name="IsCancelled">Whether the user pressed Esc.</param>
internal sealed record PointAnswer(Point3d? At, double Level, Vector3d Axis, string? Option, bool IsCancelled);

/// <summary>
/// What a command that draws objects works with: the settings for the next one, the panel that shows them, and the
/// preview.
/// </summary>
internal sealed class ObjectPrompt : IDisposable
{
    private readonly ObjectKind kind;
    private readonly bool isRemembered;

    /// <exception cref="CoreException">The core could not be opened.</exception>
    /// <param name="doc">The document.</param>
    /// <param name="kind">What is made.</param>
    /// <param name="mode">How the command runs.</param>
    /// <param name="fields">What the window shows, when that is not what it shows for this kind.</param>
    public ObjectPrompt(RhinoDoc doc, ObjectKind kind, RunMode mode, IReadOnlyList<SettingField>? fields = null)
    {
        this.kind = kind;
        Before = new SelectedBefore(doc);
        Model = Models.For(doc);
        // A script gives the same result each time, whatever was drawn before it.
        isRemembered = mode == RunMode.Interactive;
        Settings = isRemembered ? Model.Last.For(kind) : SettingField.Starting(kind);
        Form = InsertWindow.Open(doc, kind, Settings, mode == RunMode.Interactive, fields ?? SettingField.OfNew(kind),
            fields is null ? MakingWay.Of(kind) : []);
        Preview = new PreviewConduit(doc);
    }

    public DocumentModel Model { get; }

    /// <summary>What was selected when the command started.</summary>
    public SelectedBefore Before { get; }

    public JsonObject Settings { get; }

    public InsertWindow? Form { get; }

    public PreviewConduit Preview { get; }

    /// <summary>The elevation that the user sets is measured from the height at which an object is drawn.</summary>
    public static JsonObject OnPlane(JsonObject settings, double level, Units units)
    {
        JsonObject placed = settings.DeepClone().AsObject();
        placed["elevation"] = settings["elevation"]!.GetValue<double>() + (level / units.Scale);
        return placed;
    }

    public JsonObject OnPlane(double level) => OnPlane(Settings, level, Model.Units);

    /// <summary>Say so when a point was given at another height than the object gets, as a typed height is lost then.</summary>
    public void TellHeight(Point3d at, double level)
    {
        if (Math.Abs(at.Z - level) > Model.Doc.ModelAbsoluteTolerance)
        {
            RhinoApp.WriteLine($"The points are at another height than the construction plane. The {kind.Words().ToLowerInvariant()} is measured from the plane.");
        }
    }

    /// <summary>The settings on the command line: those of the window, and for a script all of them.</summary>
    private IReadOnlyList<SettingField> Offered => isRemembered ? SettingField.OfNew(kind) : SettingField.Of(kind);

    /// <summary>Ask for a point. The settings can be changed on the command line meanwhile.</summary>
    /// <param name="prompt">What to ask.</param>
    /// <param name="from">The point before it.</param>
    /// <param name="hasLine">Whether a line goes from that point to the cursor.</param>
    /// <param name="show">Shows the preview for a cursor point and the height of its construction plane.</param>
    /// <param name="others">More options, which end the question.</param>
    public PointAnswer Ask(
        string prompt, Point3d? from, bool hasLine, Action<PreviewConduit, Point3d, double>? show, params string[] others)
    {
        RhinoDoc doc = Model.Doc;
        (Point3d At, double Level)? cursor = null;
        while (true)
        {
            using PreviewGetPoint get = new(prompt, Preview, show);
            get.AcceptNothing(true);
            get.AcceptCustomMessage(true);
            // First, as the ways of making an object would be lost behind all its settings.
            Dictionary<int, string> more = others.ToDictionary(o => get.AddOption(o));
            Dictionary<int, SettingField> options = SettingPrompt.AddOptions(get, Offered, Settings, doc);
            if (from is { } start)
            {
                get.SetBasePoint(start, true);
                if (hasLine)
                {
                    get.DrawLineFromPoint(start, true);
                }
            }
            if (cursor is { } last)
            {
                show?.Invoke(Preview, last.At, last.Level);
            }
            // A click in the view can take over what was typed in the window. Then the button is down already.
            GetResult result = get.Get(cursor is not null && Eto.Forms.Mouse.Buttons == Eto.Forms.MouseButtons.Primary);
            cursor = get.Cursor ?? cursor;
            Preview.Clear();
            switch (result)
            {
                case GetResult.CustomMessage when Form?.HasWanted == true:
                    return new PointAnswer(null, 0, default, null, true);
                case GetResult.CustomMessage:
                    // A setting changed in the window, and the options show it.
                    continue;
                case GetResult.Point:
                    return new PointAnswer(get.Point(), get.PlaneHeight(doc), get.PlaneAxis(doc), null, false);
                case GetResult.Option when more.TryGetValue(get.OptionIndex(), out string? chosen):
                    return new PointAnswer(null, 0, default, chosen, false);
                case GetResult.Option:
                    SettingPrompt.Change(options[get.OptionIndex()], Settings, doc, get);
                    Form?.Refresh();
                    continue;
                default:
                    return new PointAnswer(null, 0, default, null, result != GetResult.Nothing);
            }
        }
    }

    /// <summary>Make objects in one way, and go on in another when the user chooses that, on the command line or in the window.</summary>
    /// <param name="make">Makes them in a way. It answers the way to go on in, or null when the user is done.</param>
    public void InWays(Func<string, string?> make)
    {
        string? way = MakingWay.First;
        while (way is not null)
        {
            Form?.ShowWay(way);
            string? next = make(way);
            way = Form?.TakeWanted() ?? next;
        }
    }

    /// <summary>Make a change, or say why it is not possible.</summary>
    public bool Make(params JsonObject[] edits) => Try(() =>
    {
        Model.Edit(edits);
        Model.Doc.Views.Redraw();
    });

    /// <summary>Whether a change can be made. It says why not.</summary>
    public bool IsPossible(JsonObject edit) => Try(() => Model.Core.Preview([edit]));

    private static bool Try(Action change)
    {
        try
        {
            change();
            return true;
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return false;
        }
    }

    public void Dispose()
    {
        Preview.Dispose();
        Form?.Dispose();
        // Values that cannot be would only be in the way of the next object.
        if (isRemembered && Example.Of(Model.Doc, kind, Settings).Refusal is null)
        {
            Model.Last.Keep(kind, Settings);
        }
    }
}
