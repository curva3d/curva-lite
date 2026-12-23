using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the styles of one kind of object: the list on the left, and what the chosen one is made of on the right.
/// It answers whether the user wants to keep the changes.
/// </summary>
internal abstract class StylesWindow : Dialog<bool>
{
    private readonly ListBox list = new() { Size = new Size(200, 260) };
    private readonly TextBox name = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 48 };
    private readonly ExamplePicture picture = new();
    private readonly Fold preview;

    protected StylesWindow(RhinoDoc doc, StyleDraft draft)
    {
        Draft = draft;
        Looks = new AttributesPage(doc, draft.Kind, draft.Styles, () => IsLoading ? null : Current, (old, next) =>
        {
            Try(Edits.ChangeStyle(old.Name, next, Draft.Kind), true);
            ShowStyle();
        });
        FieldList = draft.Kind == ObjectKind.Table
            ? null
            : new FieldEditor(new StyleFieldSource(
                Models.For(doc), draft.Kind.Words().ToLowerInvariant(), () => IsLoading || Current is not { } now ? null : FieldText.FieldsOf(now), fields =>
                {
                    IStyle old = Current!;
                    bool done = TryChange(old, FieldText.With(old, fields));
                    ShowStyle();
                    return done ? null : Draft.Error;
                }));
        preview = new Fold("Preview", picture);
        preview.Folded += ShowPicture;
        Title = $"{draft.Kind.Words()} styles";
        Padding = new Padding(12);
        Resizable = true;
        list.SelectedIndexChanged += (_, _) => ShowStyle();
        ListMenu();
        name.LostFocus += (_, _) => Rename();
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Enter)
            {
                Rename();
                e.Handled = true;
            }
        };
    }

    /// <summary>What it tells the user, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The tab with the own fields of the style. Table styles have none.</summary>
    internal FieldEditor? FieldList { get; }

    /// <summary>The tab with the attributes.</summary>
    internal AttributesPage Looks { get; }

    protected StyleDraft Draft { get; }

    /// <summary>Whether the window is being filled, so that a change is not one of the user.</summary>
    protected bool IsLoading { get; private set; }

    /// <summary>The style that is shown.</summary>
    /// <summary>The names that the list shows, in order, for tests.</summary>
    internal IReadOnlyList<string> ListedNames => [.. list.Items.Select(i => i.Text)];

    /// <summary>The styles as the list shows them: by name.</summary>
    private IStyle[] Sorted() => [.. Draft.Styles.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Where the style that was made first is in the list.</summary>
    private int FirstIndex() => Draft.Styles.Count == 0 ? 0 : Math.Max(0, SortedIndex(Draft.Styles[0].Name));

    private int SortedIndex(string name) => Array.FindIndex(Sorted(), s => s.Name == name);

    protected IStyle? Current => list.SelectedIndex >= 0 && list.SelectedIndex < Draft.Styles.Count ? Sorted()[list.SelectedIndex] : null;

    internal void New()
    {
        if ((Draft.Styles.Count > 0 ? Started(Draft.Styles[0].Named(Draft.FreeName("New style"))) : Blank()) is { } style)
        {
            Add(style);
        }
    }

    /// <summary>A copy of the first style, as a new style starts. Kinds with values of their own in the units of the file change them here.</summary>
    protected virtual IStyle Started(IStyle copy) => copy;

    /// <summary>Whether a style is made and changed in steps, with a wizard.</summary>
    protected virtual bool HasSteps => false;

    /// <summary>The wizard: the style that it made from the one that is changed, or from nothing, or null when it was cancelled.</summary>
    protected virtual IStyle? Steps(IStyle? existing) => null;

    /// <summary>The New button: the steps where the kind has them, else a copy of the first style.</summary>
    internal void NewStyle()
    {
        if (!HasSteps)
        {
            New();
        }
        else if (Steps(null) is { } made)
        {
            Add(made);
        }
    }

    /// <summary>The Edit button where a style can also be from a Grasshopper file: its wizard, or else the steps.</summary>
    internal void Edit()
    {
        if (HasSteps && Current is { } style && Gh.GhStyleDialogs.Of(style) is null)
        {
            EditSteps();
        }
        else
        {
            EditGrasshopper();
        }
    }

    /// <summary>Go through the steps again with the chosen style.</summary>
    internal void EditSteps()
    {
        if (HasSteps && Current is { } style && Steps(style) is { } made)
        {
            TryChange(style, made);
            ShowList(SortedIndex(made.Name));
        }
    }

    /// <summary>The first style of a kind that starts without any, or null when there is nothing to make it from.</summary>
    protected virtual IStyle? Blank() => null;

    /// <summary>
    /// The New button. Where a style can be made from a Grasshopper file, it has a menu with the two ways, and a button next to it edits one.
    /// </summary>
    private Control NewButton()
    {
        if (!Gh.GhStyleDialogs.Supports(Draft.Kind))
        {
            return HasSteps
                ? ButtonRow.Of(ButtonRow.Button("New", NewStyle), ButtonRow.Button("Steps…", EditSteps, "Go through the steps again with the chosen style"))
                : ButtonRow.Button("New", New);
        }
        ContextMenu menu = new();
        menu.Items.Add(new ButtonMenuItem((_, _) => NewStyle()) { Text = "Object style" });
        menu.Items.Add(new ButtonMenuItem((_, _) => NewGrasshopper()) { Text = "Grasshopper style" });
        Button button = new() { Text = "New" };
        button.Click += (_, _) => menu.Show(button);
        return ButtonRow.Of(button, ButtonRow.Button("Edit…", Edit, "Change the chosen style in steps, or with its Grasshopper file"));
    }

    /// <summary>
    /// The menu of a right click on the list: New (with the two ways to make a style where a Grasshopper file can be one),
    /// Duplicate, Rename and Delete, as the buttons do. The list has no folders, so it is the menu of the whole list.
    /// </summary>
    private void ListMenu()
    {
        ButtonMenuItem make = new() { Text = "New" };
        if (Gh.GhStyleDialogs.Supports(Draft.Kind))
        {
            make.Items.Add(new ButtonMenuItem((_, _) => NewStyle()) { Text = "Object style" });
            make.Items.Add(new ButtonMenuItem((_, _) => NewGrasshopper()) { Text = "Grasshopper style" });
            ListNew = make;
        }
        else
        {
            make.Click += (_, _) => New();
        }
        ButtonMenuItem rename = new((_, _) => name.Focus()) { Text = "Rename" };
        ListMenuItems = [make, new ButtonMenuItem((_, _) => Duplicate()) { Text = "Duplicate" }, rename, new ButtonMenuItem((_, _) => Delete()) { Text = "Delete" }];
        list.ContextMenu = new ContextMenu(ListMenuItems);
    }

    /// <summary>The entries of the right click menu of the list, for tests.</summary>
    internal ButtonMenuItem[] ListMenuItems { get; private set; } = [];

    /// <summary>The New entry of the right click menu of the list when it has two ways, for tests: its sub-entries are Object style and Grasshopper style.</summary>
    internal ButtonMenuItem? ListNew { get; private set; }

    /// <summary>Make a style from a Grasshopper file with the wizard.</summary>
    internal void NewGrasshopper()
    {
        if (Gh.GhStyleDialogs.Run(Draft.Doc, Draft.Kind, Draft.Styles.Select(s => s.Name), null, this, Draft.Styles.FirstOrDefault()) is { } style)
        {
            Add(style);
        }
    }

    /// <summary>Open the wizard on the chosen style, when it is from a Grasshopper file.</summary>
    internal void EditGrasshopper()
    {
        if (Current is not { } old || Gh.GhStyleDialogs.Of(old) is null)
        {
            Say("This style is not made from a Grasshopper file.");
            return;
        }
        if (Gh.GhStyleDialogs.Run(Draft.Doc, Draft.Kind, Draft.Styles.Select(s => s.Name), old, this) is { } style)
        {
            TryChange(old, style);
            ShowList(SortedIndex(style.Name));
        }
    }

    internal void Duplicate()
    {
        if (Current is { } style)
        {
            Add(style.Named(Draft.FreeName($"{style.Name} copy")));
        }
    }

    internal void Delete()
    {
        if (Current is { } style)
        {
            int index = list.SelectedIndex;
            Try(Edits.DeleteStyle(style.Name, Draft.Kind));
            ShowList(Math.Min(index, Draft.Styles.Count - 1));
        }
    }

    /// <summary>Give the style the name that was typed.</summary>
    internal void Rename()
    {
        if (!IsLoading && Current is { } style && name.Text.Trim() != style.Name)
        {
            TryChange(style, style.Named(name.Text));
            // A refused name leaves the style where it is; a renamed one moves to its place in the list.
            int place = SortedIndex(style.Name);
            ShowList(Math.Max(0, place >= 0 ? place : SortedIndex(name.Text.Trim())));
        }
    }

    internal void Select(string style, string? newName = null)
    {
        list.SelectedIndex = SortedIndex(style);
        name.Text = newName ?? style;
    }

    /// <summary>Put everything in the window. The controls of the derived window are there now.</summary>
    protected void Fill(params TableRow[] rows)
    {
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close(true);
        AbortButton = new Button { Text = "Cancel" };
        AbortButton.Click += (_, _) => Close(false);
        TabControl tabs = new()
        {
            Pages =
            {
                new TabPage { Text = "Style", Content = new TableLayout(rows) { Spacing = new Size(6, 6) }, Padding = new Padding(6) },
                new TabPage { Text = "Attributes", Content = Looks, Padding = new Padding(6) },
            },
        };
        if (FieldList is not null)
        {
            tabs.Pages.Add(new TabPage { Text = "Fields", Content = FieldList, Padding = new Padding(6) });
        }
        TableLayout right = new(
        [
            new TableLayout(new TableRow(
                new Label { Text = "Name", VerticalAlignment = VerticalAlignment.Center }, new TableCell(name, true)))
            { Spacing = new Size(6, 0) },
            new TableRow(tabs) { ScaleHeight = true },
            preview,
            message,
        ])
        { Spacing = new Size(6, 6) };
        TableLayout left = new(
            ButtonRow.Of(NewButton(), ButtonRow.Button("Duplicate", Duplicate), ButtonRow.Button("Rename", () => name.Focus(), "Type the new name in the Name box"), ButtonRow.Button("Delete", Delete)),
            new TableRow(list) { ScaleHeight = true },
            ButtonRow.Of(ButtonRow.Button("Import…", () => Carry(true)), ButtonRow.Button("Export…", () => Carry(false), "Writes the styles of this kind as they are in the file now.")))
        { Spacing = new Size(6, 6) };
        Content = new TableLayout(
            new TableRow(new TableCell(left), new TableCell(right, true)) { ScaleHeight = true },
            new TableRow(new TableCell(), new TableCell(ButtonRow.Of(null, ok, AbortButton))))
        { Spacing = new Size(12, 8) };
        ShowList(FirstIndex());
    }

    /// <summary>Take styles from a file or write them to one.</summary>
    private void Carry(bool import)
    {
        string? said = import ? StylesCarrying.Import(Draft.Model.Doc, Draft) : StylesCarrying.Export(Draft);
        if (said is not null)
        {
            message.Text = said;
        }
        if (import)
        {
            ShowList(FirstIndex());
        }
    }

    /// <summary>Show what the chosen style is made of.</summary>
    protected abstract void ShowParts();

    /// <summary>What a window does once its derived windows have shown their parts.</summary>
    protected virtual void AfterParts()
    {
    }

    protected bool TryChange(IStyle old, IStyle next) => Try(Edits.ChangeStyle(old.Name, next, Draft.Kind));

    protected void ShowStyle()
    {
        if (IsLoading)
        {
            return;
        }
        IsLoading = true;
        name.Text = Current?.Name ?? "";
        ShowParts();
        AfterParts();
        Looks.Show(Current);
        ShowPicture();
        FieldList?.Refresh();
        IsLoading = false;
    }

    private void Add(IStyle style)
    {
        Try(Edits.AddStyle(style, Draft.Kind));
        ShowList(Math.Max(0, SortedIndex(style.Name)));
    }

    /// <summary>The picture of the style, for tests.</summary>
    internal ExamplePicture Picture => picture;

    /// <summary>The part with the picture, for tests.</summary>
    internal Fold Preview => preview;

    /// <summary>Draw the chosen style on an example of its kind, in plan and in 3D, from what the core makes of it.</summary>
    private void ShowPicture()
    {
        if (!preview.Expanded || Current is not { } style)
        {
            return;
        }
        try
        {
            if (Gh.GhStyleDialogs.Of(style) is { } gh)
            {
                // The shape comes from the definition, which Rhino runs: the core makes nothing to draw.
                picture.Show(Gh.GhPicture.Of(gh, out string problem), problem);
                return;
            }
            JsonObject settings = SettingField.Starting(Draft.Kind);
            settings["style"] = style.Name;
            Looks looks = Example.Of(Draft.Doc, Draft.Kind, settings);
            picture.Show(looks.Lines, looks.Refusal ?? "");
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or NullReferenceException)
        {
            picture.Show([], "No picture for this style.");
        }
    }

    /// <summary>Tell the user something about the style that is shown.</summary>
    protected void Say(string text) => message.Text = text;

    private bool Try(JsonObject edit, bool looks = false)
    {
        bool done = Draft.Try(edit, looks);
        message.Text = Draft.Error ?? "";
        return done;
    }

    private void ShowList(int selected)
    {
        IsLoading = true;
        list.Items.Clear();
        list.Items.AddRange(Sorted().Select(s => new ListItem { Text = s.Name }));
        list.SelectedIndex = selected;
        IsLoading = false;
        ShowStyle();
    }
}
