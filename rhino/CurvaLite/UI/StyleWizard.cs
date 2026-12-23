using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>A kind that a new style can be.</summary>
/// <param name="Name">What the user sees.</param>
/// <param name="Make">The style as this kind.</param>
/// <param name="Is">Whether a style is of this kind.</param>
internal sealed record WizardKind(string Name, Func<IStyle, IStyle> Make, Func<IStyle, bool> Is);

/// <summary>A part that a style can do without.</summary>
internal sealed record WizardPart(string Name, Func<IStyle, bool> Has, Func<IStyle, bool, IStyle> With);

/// <summary>A size of the style.</summary>
/// <param name="Applies">Whether the style has a use for it.</param>
internal sealed record WizardSize(string Name, Func<IStyle, double> Read, Func<IStyle, double, IStyle> Write, Func<IStyle, bool> Applies);

/// <summary>What the steps of a kind of style ask.</summary>
internal sealed record WizardQuestions(WizardKind[] Kinds, WizardPart[] Parts, WizardSize[] Sizes);

/// <summary>
/// The steps that make or change a style of doors or windows: its name and kind, its parts, and its sizes, with a picture
/// of the style as it will be. It answers the style, or null when it was cancelled.
/// </summary>
internal sealed class StyleWizard : Dialog<IStyle?>
{
    private const string AsItIs = "As it is";
    private static readonly string[] StepNames = ["Kind", "Parts", "Sizes"];

    private readonly RhinoDoc doc;
    private readonly WizardQuestions ask;
    private readonly IReadOnlyCollection<string> usedNames;
    private readonly Func<IStyle, Looks> look;
    private readonly string what;
    private readonly bool isNew;
    private readonly Panel page = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 40 };
    private readonly ExamplePicture picture = new();
    private readonly Button back = new() { Text = "Back" };
    private readonly Button next = new() { Text = "Next" };
    private readonly TextBox nameBox = new();
    private readonly RadioButtonList kindList = new() { Orientation = Orientation.Vertical };
    private readonly Dictionary<string, CheckBox> partBoxes = [];
    private readonly Dictionary<string, TextBox> sizeBoxes = [];

    private IStyle made;
    private int step;
    private bool isFilling;

    /// <param name="what">What the style is for, such as "door".</param>
    /// <param name="start">The style to change, or what a new one starts from.</param>
    /// <param name="used">The names of the other styles.</param>
    /// <param name="preview">What an object with a style looks like, or why it cannot be made.</param>
    public StyleWizard(RhinoDoc doc, string what, WizardQuestions ask, IStyle start, bool isNew, IReadOnlyCollection<string> used, Func<IStyle, Looks> preview)
    {
        (this.doc, this.what, this.ask, this.isNew, usedNames, look) = (doc, what, ask, isNew, used, preview);
        made = start;
        nameBox.Text = start.Name;
        Padding = new Padding(12);
        Resizable = true;
        MinimumSize = new Size(360, 440);
        back.Click += (_, _) => Back();
        next.Click += (_, _) => Next();
        Button cancel = new() { Text = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        AbortButton = cancel;
        kindList.Items.AddRange(ask.Kinds.Select(k => new ListItem { Text = k.Name, Key = k.Name }));
        if (!isNew && !ask.Kinds.Any(k => k.Is(start)))
        {
            kindList.Items.Add(new ListItem { Text = AsItIs, Key = AsItIs });
        }
        kindList.SelectedKey = ask.Kinds.FirstOrDefault(k => k.Is(start))?.Name ?? (isNew ? ask.Kinds[0].Name : AsItIs);
        if (isNew)
        {
            made = Kind(kindList.SelectedKey, made);
        }
        kindList.SelectedKeyChanged += (_, _) => ChooseKind(kindList.SelectedKey);
        Content = new TableLayout(
            new TableRow(new TableCell(page, true)) { ScaleHeight = true },
            new TableRow(new TableCell(picture, true)),
            new TableRow(new TableCell(message, true)),
            new TableRow(new TableCell(ButtonRow.Of(null, back, next, cancel), true)))
        { Spacing = new Size(10, 8) };
        ShowStep(0);
    }

    /// <summary>The step that is shown, from 1, for tests.</summary>
    internal int Step => step + 1;

    /// <summary>What it tells the user, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The picture of the style as it will be, for tests.</summary>
    internal ExamplePicture Picture => picture;

    /// <summary>The style that the steps describe.</summary>
    internal IStyle Made => made.Named(nameBox.Text.Trim());

    internal void SetName(string text) => nameBox.Text = text;

    /// <summary>Choose a kind by its name.</summary>
    internal void ChooseKind(string name)
    {
        made = Kind(name, made);
        kindList.SelectedKey = name;
        ShowPicture();
    }

    /// <summary>Tick or untick a part by its name.</summary>
    internal void Tick(string part, bool isOn)
    {
        WizardPart chosen = ask.Parts.Single(p => p.Name == part);
        if (chosen.Has(made) != isOn)
        {
            made = chosen.With(made, isOn);
        }
        if (partBoxes.TryGetValue(part, out CheckBox? box))
        {
            box.Checked = isOn;
        }
        ShowPicture();
    }

    /// <summary>The names of the sizes that are asked now, for tests.</summary>
    internal IEnumerable<string> Sizes => ask.Sizes.Where(s => s.Applies(made)).Select(s => s.Name);

    /// <summary>Type a size. What is not a length is kept out and said.</summary>
    internal void TypeSize(string name, string text)
    {
        WizardSize size = ask.Sizes.Single(s => s.Name == name);
        if (SettingField.ReadLength(text, doc, out double metres))
        {
            made = size.Write(made, metres);
            message.Text = "";
            ShowPicture();
        }
        else
        {
            message.Text = $"{name}: “{text}” is not a length.";
        }
        if (sizeBoxes.TryGetValue(name, out TextBox? box))
        {
            box.Text = SettingField.ShowExactly(size.Read(made), doc);
        }
    }

    /// <summary>Go to the next step, or say what is wrong. The last step finishes.</summary>
    internal void Next()
    {
        message.Text = "";
        Commit();
        if (message.Text.Length > 0)
        {
            return;
        }
        if (Problem() is { } problem)
        {
            message.Text = problem;
            return;
        }
        if (step == StepNames.Length - 1)
        {
            Close(Made);
            return;
        }
        ShowStep(step + 1);
    }

    internal void Back()
    {
        Commit();
        message.Text = "";
        if (step > 0)
        {
            ShowStep(step - 1);
        }
    }

    private IStyle Kind(string name, IStyle style) => ask.Kinds.FirstOrDefault(k => k.Name == name)?.Make(style) ?? style;

    private string? Problem()
    {
        string name = nameBox.Text.Trim();
        if (name.Length == 0)
        {
            return "The style needs a name.";
        }
        if (usedNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return $"There is already a style named “{name}”.";
        }
        // The sizes are judged when all of them have been asked.
        return step == StepNames.Length - 1 ? look(made).Refusal : null;
    }

    /// <summary>Take over what is typed and not yet left.</summary>
    private void Commit()
    {
        foreach ((string name, TextBox box) in sizeBoxes.ToArray())
        {
            WizardSize size = ask.Sizes.Single(s => s.Name == name);
            if (box.Text != SettingField.ShowExactly(size.Read(made), doc))
            {
                TypeSize(name, box.Text);
            }
        }
    }

    private void ShowStep(int to)
    {
        step = to;
        isFilling = true;
        partBoxes.Clear();
        sizeBoxes.Clear();
        // A control can be in one page only, so it is taken out of the old one first.
        page.Content = null;
        page.Content = to switch
        {
            0 => KindStep(),
            1 => PartStep(),
            _ => SizeStep(),
        };
        Title = $"{(isNew ? $"New {what} style" : $"{char.ToUpperInvariant(what[0])}{what[1..]} style")}, step {to + 1} of {StepNames.Length}: {StepNames[to]}";
        next.Text = to == StepNames.Length - 1 ? "Finish" : "Next";
        back.Enabled = to > 0;
        message.Text = "";
        isFilling = false;
        ShowPicture();
    }

    private Control KindStep()
    {
        nameBox.Detach();
        kindList.Detach();
        return new TableLayout(
            new TableRow(new Label { Text = "Name of the style" }),
            new TableRow(nameBox),
            new TableRow(new Label { Text = $"Which kind of {what}?" }),
            new TableRow(kindList) { ScaleHeight = true })
        { Spacing = new Size(6, 6) };
    }

    private Control PartStep()
    {
        TableLayout table = new() { Spacing = new Size(6, 6) };
        table.Rows.Add(new TableRow(new Label { Text = "Which parts does it have?" }));
        foreach (WizardPart part in ask.Parts)
        {
            CheckBox box = new() { Text = part.Name, Checked = part.Has(made) };
            box.CheckedChanged += (_, _) =>
            {
                if (!isFilling)
                {
                    Tick(part.Name, box.Checked == true);
                }
            };
            partBoxes[part.Name] = box;
            table.Rows.Add(new TableRow(box));
        }
        table.Rows.Add(new TableRow { ScaleHeight = true });
        return table;
    }

    private Control SizeStep()
    {
        TableLayout table = new() { Spacing = new Size(8, 4) };
        foreach (WizardSize size in ask.Sizes.Where(s => s.Applies(made)))
        {
            TextBox box = new() { Text = SettingField.ShowExactly(size.Read(made), doc) };
            box.LostFocus += (_, _) =>
            {
                if (!isFilling && box.Text != SettingField.ShowExactly(size.Read(made), doc))
                {
                    TypeSize(size.Name, box.Text);
                }
            };
            sizeBoxes[size.Name] = box;
            table.Rows.Add(new TableRow(new Label { Text = size.Name, VerticalAlignment = VerticalAlignment.Center }, new TableCell(box, true)));
        }
        table.Rows.Add(new TableRow { ScaleHeight = true });
        return table;
    }

    private void ShowPicture()
    {
        Looks looks = look(made);
        picture.Show(looks.Lines, looks.Refusal ?? "");
    }
}
