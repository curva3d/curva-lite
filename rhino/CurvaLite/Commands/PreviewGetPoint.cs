using System.Text.Json.Nodes;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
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
    private readonly Action<PreviewConduit, Point3d> show;

    /// <param name="show">Shows the preview for a cursor point.</param>
    public PreviewGetPoint(string prompt, PreviewConduit preview, Action<PreviewConduit, Point3d> show)
    {
        (this.preview, this.show) = (preview, show);
        SetCommandPrompt(prompt);
        // Walls that the preview changes are drawn differently, so the whole view has to be drawn.
        FullFrameRedrawDuringGet = true;
    }

    /// <summary>Let the settings be changed on the command line too.</summary>
    /// <returns>The field of each option, by its index.</returns>
    public Dictionary<int, SettingField> AddSettings(ObjectKind kind, JsonObject settings, RhinoDoc doc)
    {
        Dictionary<int, SettingField> options = [];
        foreach (SettingField field in SettingField.Of(kind).Where(f => f.Kind != FieldKind.Choice || f.Choices.Length > 1))
        {
            string value = field.Show(settings[field.Key], doc).Replace(' ', '_');
            int index = value.Length > 0 && field.Kind != FieldKind.Text
                ? AddOption(field.Option, value)
                : AddOption(field.Option);
            options[index] = field;
        }
        return options;
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(GetPointMouseEventArgs e)
    {
        show(preview, e.Point);
        base.OnMouseMove(e);
    }
}

/// <summary>Asks for the value of a setting on the command line.</summary>
internal static class SettingPrompt
{
    /// <summary>Change one setting as the user types it. Nothing changes when the user stops.</summary>
    public static void Ask(SettingField field, JsonObject settings, RhinoDoc doc)
    {
        string now = field.Show(settings[field.Key], doc);
        while (true)
        {
            using GetString get = new();
            get.SetCommandPrompt(field.Label);
            get.AcceptNothing(true);
            if (now.Length > 0)
            {
                get.SetDefaultString(now);
            }
            foreach (string choice in Choices(field))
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
            if (typed is null)
            {
                return;
            }
            if (field.Read(typed, doc, out JsonNode? value))
            {
                settings[field.Key] = value;
                return;
            }
            RhinoApp.WriteLine($"“{typed}” is not a value for {field.Label}.");
        }
    }

    private static IEnumerable<string> Choices(SettingField field) => field.Kind switch
    {
        FieldKind.Toggle => ["Yes", "No"],
        FieldKind.Choice => field.Choices.Select(c => c.Label),
        FieldKind.AutomaticLength => ["Automatic"],
        _ => [],
    };
}