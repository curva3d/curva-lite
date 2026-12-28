using System.Text.Json.Nodes;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Asks for a point and shows what it would do. Points, lengths and angles can be typed, and object snaps
/// and Ortho work, because it is Rhino's own point picking.
/// </summary>
internal sealed class PreviewGetPoint : GetPoint
{
    private readonly PreviewConduit preview;
    private readonly Action<PreviewConduit, Point3d, double>? show;

    /// <param name="prompt">What to ask.</param>
    /// <param name="preview">Where to draw.</param>
    /// <param name="show">Shows the preview for a cursor point and the height of its construction plane. Null when only <see cref="Moved"/> is used.</param>
    public PreviewGetPoint(string prompt, PreviewConduit preview, Action<PreviewConduit, Point3d, double>? show)
    {
        (this.preview, this.show) = (preview, show);
        SetCommandPrompt(prompt);
        // A script can close a layout and draw at once.
        ActiveViews.Keep(RhinoDoc.ActiveDoc);
        // Walls that the preview changes are drawn differently, so the whole view has to be drawn.
        FullFrameRedrawDuringGet = true;
        // The corners of the reference plans of the active view can be snapped to.
        if (RhinoDoc.ActiveDoc is { Views.ActiveView: { } active } doc)
        {
            AddSnapPoints(Display.ReferencePlans.SnapPoints(doc, active.ActiveViewport));
        }
    }

    /// <summary>The cursor moved to a point in a view.</summary>
    public event Action<RhinoViewport, Point3d>? Moved;

    /// <summary>Where the cursor was last, with the height of its construction plane, or null when it was in no view.</summary>
    public (Point3d At, double Level)? Cursor { get; private set; }

    /// <summary>Let a control point be dragged, or picked up with one click and put down with the next.</summary>
    /// <param name="isMouseDown">Whether the mouse button is down on it already.</param>
    /// <param name="from">Where it is.</param>
    /// <param name="near">A move as small as this is none.</param>
    public Point3d? Pick(bool isMouseDown, Point3d from, double near)
    {
        if (Get(isMouseDown) == GetResult.Point)
        {
            // A click without a drag picks the point up: the next click puts it down.
            if (!isMouseDown || Point().DistanceTo(from) > near)
            {
                return Point();
            }
            if (Get() == GetResult.Point)
            {
                return Point();
            }
        }
        return null;
    }

    /// <summary>The height of the construction plane on which the point was given.</summary>
    public double PlaneHeight(RhinoDoc doc) => HeightIn(ViewportOf(doc));

    /// <summary>The level direction of the x axis of that plane, and in a plane that stands on end the world's.</summary>
    public Vector3d PlaneAxis(RhinoDoc doc)
    {
        Vector3d x = ViewportOf(doc)?.ConstructionPlane().XAxis ?? Vector3d.XAxis;
        x.Z = 0;
        return x.Length > 1e-6 ? x : Vector3d.XAxis;
    }

    private RhinoViewport? ViewportOf(RhinoDoc doc) => View()?.ActiveViewport ?? doc.Views.ActiveView?.ActiveViewport;

    /// <summary>
    /// Walls and doors stand upright on one level, also on a tilted plane. The plane's origin gives the level,
    /// so it does not depend on where on the plane the point is.
    /// </summary>
    private static double HeightIn(RhinoViewport? viewport) => viewport?.ConstructionPlane().OriginZ ?? 0;

    /// <inheritdoc/>
    protected override void OnMouseMove(GetPointMouseEventArgs e)
    {
        Cursor = (e.Point, HeightIn(e.Viewport));
        show?.Invoke(preview, e.Point, HeightIn(e.Viewport));
        Moved?.Invoke(e.Viewport, e.Point);
        base.OnMouseMove(e);
    }
}

/// <summary>Reads the value of a setting on the command line.</summary>
internal static class SettingPrompt
{
    /// <summary>Let the settings be changed on the command line too.</summary>
    /// <returns>The field of each option, by its index.</returns>
    public static Dictionary<int, SettingField> AddOptions(GetBaseClass get, IReadOnlyList<SettingField> fields, JsonObject settings, RhinoDoc doc)
    {
        Dictionary<int, SettingField> options = [];
        foreach (SettingField field in fields.Where(f => !f.IsOnlyShown && !f.IsOnlyInPanel && f.IsUsed(doc, [settings]) && (f.Kind != FieldKind.Choice || f.Choices.Length > 1)))
        {
            string shown = field.Show(settings[field.Key], doc);
            string value = field.IsStyle ? SettingField.AsOption(shown) : shown.Replace(' ', '_');
            int index = value.Length > 0 && field.Kind != FieldKind.Text
                ? get.AddOption(field.Option, value)
                : get.AddOption(field.Option);
            options[index] = field;
        }
        return options;
    }

    /// <summary>What was typed after the = of the option that was chosen, or null when nothing was, as after a click.</summary>
    public static string? Typed(GetBaseClass get) =>
        get.Option()?.StringOptionValue?.Trim('"') is { Length: > 0 } typed ? typed : null;

    /// <summary>
    /// Change the setting whose option was chosen: to the value typed with it, as in Height=3, and else to the answer to
    /// a question. A typed value that cannot be read changes nothing. Asking then would take what a script gives next.
    /// </summary>
    public static void Change(SettingField field, JsonObject settings, RhinoDoc doc, GetBaseClass get)
    {
        if (Typed(get) is not { } typed)
        {
            Ask(field, settings, doc);
        }
        else if (!TrySet(field, settings, doc, typed))
        {
            RhinoApp.WriteLine($"“{typed}” is not a value for {field.Label}.");
        }
    }

    private static bool TrySet(SettingField field, JsonObject settings, RhinoDoc doc, string typed)
    {
        if (!field.Read(typed, doc, out JsonNode? value))
        {
            return false;
        }
        SettingField.Set(settings, field, value, doc);
        return true;
    }

    /// <summary>Change one setting as the user types it. Nothing changes when the user stops.</summary>
    private static void Ask(SettingField field, JsonObject settings, RhinoDoc doc)
    {
        string now = field.Show(settings[field.Key], doc);
        while (true)
        {
            using GetString get = new();
            get.SetCommandPrompt(field.Label);
            get.AcceptNothing(true);
            if (now.Length > 0)
            {
                get.SetDefaultString(field.IsStyle ? SettingField.AsOption(now) : now);
            }
            foreach (string choice in Choices(field, doc))
            {
                get.AddOption(choice);
            }
            GetResult result = field.Kind == FieldKind.Text ? get.GetLiteralString() : get.Get();
            string? typed = result switch
            {
                GetResult.String => get.StringResult(),
                GetResult.Option => get.Option().EnglishName,
                _ => null,
            };
            if (typed is null || TrySet(field, settings, doc, typed))
            {
                return;
            }
            RhinoApp.WriteLine($"“{typed}” is not a value for {field.Label}.");
        }
    }

    private static IEnumerable<string> Choices(SettingField field, RhinoDoc doc) => field.Kind switch
    {
        FieldKind.Toggle => ["Yes", "No"],
        FieldKind.Profile => field.ChoicesIn(doc).Select(c => SettingField.AsOption(c.Label)).Distinct().Where(CommandLineOption.IsValidOptionName),
        FieldKind.Choice => field.Choices.Select(c => SettingField.AsOption(c.Label)),
        _ when field.IsStyle => field.ChoicesIn(doc).Select(c => SettingField.AsOption(c.Label)).Distinct()
            .Where(CommandLineOption.IsValidOptionName),
        FieldKind.AutomaticLength or FieldKind.AutomaticCount => ["Automatic"],
        _ => [],
    };
}