using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>What the insert window shows: the settings of the next object in their groups, and a picture of it.</summary>
internal sealed class InsertView : Panel
{
    private readonly RhinoDoc doc;
    private readonly JsonObject settings;
    private readonly ObjectKind kind;
    private readonly ExamplePicture picture = new();
    private readonly Fold preview;
    private string? pictured;

    /// <param name="doc">The document.</param>
    /// <param name="kind">What will be made.</param>
    /// <param name="settings">Its settings, which this changes.</param>
    /// <param name="fields">What can be changed, when that is not everything.</param>
    public InsertView(RhinoDoc doc, ObjectKind kind, JsonObject settings, IReadOnlyList<SettingField>? fields = null)
    {
        (this.doc, this.kind, this.settings) = (doc, kind, settings);
        JsonObject known = SettingField.WithSizes(kind, settings, null, doc);
        // An object that is not there yet has no area, but the thickness of its style is known.
        Settings = new SettingsControl([.. (fields ?? SettingField.Of(kind)).Where(f => !IsMeasured(f.Kind) || known[f.Key] is not null)]);
        Settings.Changed += (field, value) =>
        {
            settings[field.Key] = value;
            Refresh();
        };
        Settings.Folded += () => Resized?.Invoke();
        preview = new Fold("Preview", picture);
        preview.Folded += () =>
        {
            ShowPicture();
            Resized?.Invoke();
        };
        Content = new TableLayout(Settings, new Panel { Content = preview, Padding = new Padding(8, 0, 8, 8) }, null);
        Refresh();
    }

    /// <summary>The height that it needs may have changed.</summary>
    public event Action? Resized;

    public string Title => kind.Words();

    public SettingsControl Settings { get; }

    /// <summary>The picture, for tests.</summary>
    internal ExamplePicture Picture => picture;

    /// <summary>The part with the picture, for tests.</summary>
    internal Fold Preview => preview;

    /// <summary>Show the settings again after something else changed them.</summary>
    public void Refresh()
    {
        Settings.Show(doc, [SettingField.WithSizes(kind, settings, null, doc)]);
        ShowPicture();
        Resized?.Invoke();
    }

    private static bool IsMeasured(FieldKind kind) => kind is FieldKind.ShownArea or FieldKind.ShownVolume or FieldKind.ShownLength;

    /// <summary>Work out the picture when it is in sight and something changed.</summary>
    private void ShowPicture()
    {
        string now = settings.ToJsonString();
        if (!preview.Expanded || now == pictured)
        {
            return;
        }
        pictured = now;
        try
        {
            picture.Show(Example.Of(doc, kind, settings));
        }
        catch (CoreException e)
        {
            picture.Show([], e.Message);
        }
    }
}
