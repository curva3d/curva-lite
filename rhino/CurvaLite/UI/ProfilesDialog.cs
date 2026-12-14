using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the column styles or the beam styles, which have a profile. It only shows the sizes that its kind uses.</summary>
internal sealed class ProfilesDialog : StylesWindow
{
    private sealed record SizeField(string Key, string Label, Func<ProfileStyle, double> Read, Func<ProfileStyle, double, ProfileStyle> Write);

    private static readonly SizeField[] Sizes =
    [
        new("width", "Width", s => s.Profile.Width, (s, v) => s with { Profile = s.Profile with { Width = v } }),
        new("depth", "Depth", s => s.Profile.Depth, (s, v) => s with { Profile = s.Profile with { Depth = v } }),
        new("web_thickness", "Web thickness", s => s.Profile.WebThickness, (s, v) => s with { Profile = s.Profile with { WebThickness = v } }),
        new("flange_thickness", "Flange thickness", s => s.Profile.FlangeThickness, (s, v) => s with { Profile = s.Profile with { FlangeThickness = v } }),
        new("wall_thickness", "Thickness", s => s.Profile.WallThickness, (s, v) => s with { Profile = s.Profile with { WallThickness = v } }),
        new("height", "Height", s => s.Height ?? 0, (s, v) => s with { Height = v }),
    ];

    private readonly RhinoDoc doc;
    private readonly ProfileChoices choices;
    private readonly DropDown kinds = new();
    private readonly DropDown materials = new();
    private readonly Dictionary<SizeField, (Label Label, TextBox Box)> sizes = [];

    public ProfilesDialog(RhinoDoc doc, StyleDraft draft)
        : base(draft)
    {
        (this.doc, choices) = (doc, draft.Profiles);
        Prepare(kinds, choices.Kinds, (s, key) => s with { Profile = s.Profile with { Kind = key } });
        Prepare(materials, choices.Materials, (s, key) => s with { Material = key });
        TableLayout table = new() { Spacing = new Size(8, 4) };
        void Add(Label label, Control control)
        {
            label.VerticalAlignment = VerticalAlignment.Center;
            table.Rows.Add(new TableRow(new TableCell(label), new TableCell(control, true)));
        }
        Add(new Label { Text = "Profile", Width = 110 }, kinds);
        foreach (SizeField size in Sizes)
        {
            (Label label, TextBox box) = (new Label(), new TextBox { Width = 240 });
            sizes[size] = (label, box);
            box.LostFocus += (_, _) => Commit(size.Key);
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Keys.Enter)
                {
                    Commit(size.Key);
                    e.Handled = true;
                }
            };
            Add(label, box);
        }
        Add(new Label { Text = "Material" }, materials);
        Fill(table, new TableRow { ScaleHeight = true });
    }

    /// <summary>The style that is shown.</summary>
    internal ProfileStyle? Chosen => (ProfileStyle?)Current;

    /// <summary>The sizes that are shown, with their names, for tests.</summary>
    internal IEnumerable<(string Label, string Value)> ShownSizes =>
        sizes.Values.Where(s => s.Box.Visible).Select(s => (s.Label.Text, s.Box.Text));

    /// <summary>Choose another kind of profile.</summary>
    internal void ChooseKind(string key) => kinds.SelectedKey = key;

    internal void ChooseMaterial(string key) => materials.SelectedKey = key;

    /// <summary>Type a size.</summary>
    internal void Type(string key, string text)
    {
        sizes.First(s => s.Key.Key == key).Value.Box.Text = text;
        Commit(key);
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        kinds.SelectedKey = Chosen?.Profile.Kind;
        materials.SelectedKey = Chosen?.Material;
        string[] used = choices.Kinds.FirstOrDefault(k => k.Key == Chosen?.Profile.Kind)?.Sizes ?? [];
        // A round profile has one size across.
        bool isRound = used.Contains("width") && !used.Contains("depth");
        foreach ((SizeField size, (Label label, TextBox box)) in sizes)
        {
            label.Visible = box.Visible = size.Key == "height" ? Chosen?.Height is not null : used.Contains(size.Key);
            label.Text = isRound && size.Key == "width" ? "Diameter" : size.Label;
            box.Text = Chosen is { } style ? SettingField.ShowExactly(size.Read(style), doc) : "";
        }
    }

    private void Prepare(DropDown list, ProfileChoice[] all, Func<ProfileStyle, string, ProfileStyle> write)
    {
        list.Items.AddRange(all.Select(c => new ListItem { Text = c.Label, Key = c.Key }));
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!IsLoading && list.SelectedIndex >= 0 && Chosen is { } style)
            {
                Change(style, write(style, list.SelectedKey));
            }
        };
    }

    private void Commit(string key)
    {
        (SizeField size, (Label _, TextBox box)) = sizes.First(s => s.Key.Key == key);
        if (!IsLoading && Chosen is { } style && box.Text != SettingField.ShowExactly(size.Read(style), doc))
        {
            // What cannot be read becomes nothing, which the core refuses with the reason.
            Change(style, size.Write(style, SettingField.ReadLength(box.Text, doc, out double metres) ? metres : 0));
        }
    }

    private void Change(ProfileStyle old, ProfileStyle next)
    {
        if (next != old)
        {
            TryChange(old, next);
        }
        ShowStyle();
    }
}
