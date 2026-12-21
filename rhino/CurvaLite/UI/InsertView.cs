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
    private Looks? pictured;
    private (string Settings, Looks Looks)? last;

    /// <param name="doc">The document.</param>
    /// <param name="kind">What will be made.</param>
    /// <param name="settings">Its settings, which this changes.</param>
    /// <param name="fields">What can be changed, when that is not everything.</param>
    /// <param name="ways">The ways of making it, when there is more than one.</param>
    public InsertView(
        RhinoDoc doc, ObjectKind kind, JsonObject settings, IReadOnlyList<SettingField>? fields = null, MakingWay[]? ways = null)
    {
        (this.doc, this.kind, this.settings) = (doc, kind, settings);
        JsonObject known = SettingField.WithSizes(kind, settings, null, doc);
        // An object that is not there yet has no area, but the thickness of its style is known.
        Settings = new SettingsControl([.. (fields ?? SettingField.Of(kind)).Where(f => !IsMeasured(f.Kind) || known[f.Key] is not null)]);
        Settings.Changed += (field, value) => Guard.Run(() => Change(field, value));
        Settings.Folded += () => Resized?.Invoke();
        preview = new Fold("Preview", picture);
        preview.Folded += () =>
        {
            ShowPicture();
            Resized?.Invoke();
        };
        Panel below = new() { Content = preview, Padding = new Padding(8, 0, 8, 8) };
        if (ways is { Length: > 1 })
        {
            Ways = new WayRow(ways);
        }
        // A row that is added to a table later does not show.
        Content = Ways is null ? new TableLayout(Settings, below, null) : new TableLayout(Ways, Settings, below, null);
        Refresh();
    }

    /// <summary>The height that it needs may have changed.</summary>
    public event Action? Resized;

    /// <summary>The user changed a setting to a value that can be used.</summary>
    public event Action? Edited;

    /// <summary>The ways of making the object, or null when there is only one.</summary>
    public WayRow? Ways { get; }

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

    private void Change(SettingField field, JsonNode? value)
    {
        (string Settings, Looks Looks)? before = last is { } known && known.Settings == settings.ToJsonString() ? known : null;
        JsonObject old = settings.DeepClone().AsObject();
        SettingField.Set(settings, field, value, doc);
        // What could not be made before can need more than one change.
        if (Work().Refusal is { } why && (before?.Looks ?? Example.Of(doc, kind, old)).Refusal is null)
        {
            old.ToList().ForEach(p => settings[p.Key] = p.Value?.DeepClone());
            last = before;
            RhinoApp.WriteLine(why);
            Refresh();
            return;
        }
        Refresh();
        Edited?.Invoke();
    }

    /// <summary>What an object with the settings of now looks like. It is worked out once, for the check and for the picture.</summary>
    private Looks Work()
    {
        string now = settings.ToJsonString();
        if (last is not { } known || known.Settings != now)
        {
            last = known = (now, Example.Of(doc, kind, settings));
        }
        return known.Looks;
    }

    private static bool IsMeasured(FieldKind kind) => kind is FieldKind.ShownArea or FieldKind.ShownVolume or FieldKind.ShownLength;

    /// <summary>Work out the picture when it is in sight and something changed.</summary>
    private void ShowPicture()
    {
        if (preview.Expanded && Work() is { } now && now != pictured)
        {
            pictured = now;
            picture.Show(now.Lines, now.Refusal ?? "");
        }
    }
}
