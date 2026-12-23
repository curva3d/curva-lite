using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The window with the styles of furniture, elements or annotations. A style is a block for the model, a block for plans, or
/// both; an annotation has the block for plans only. A block comes from the file, or from another file that is brought in.
/// </summary>
internal sealed class FurnitureDialog : ValuesWindow<FurnitureStyle>
{
    private readonly RhinoDoc doc;
    private readonly ObjectKind kind;
    private readonly DropDown model;
    private readonly DropDown plan;
    private readonly Button[] bring;
    private readonly TableLayout styleInputs = new() { Spacing = new Eto.Drawing.Size(6, 4) };

    public FurnitureDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        this.doc = doc;
        kind = draft.Kind;
        model = AddChoice("model", "Block for the model", Choices(), s => s.Blocks.Model ?? "", (s, key) => With(s, key, s.Blocks.Plan, true));
        plan = AddChoice("plan", "Block for plans", Choices(), s => s.Blocks.Plan ?? "", (s, key) => With(s, s.Blocks.Model, key, false));
        AddLength("width", "Width", s => s.Size[0], (s, v) => s with { Size = [v, s.Size[1], s.Size[2]] });
        AddLength("depth", "Depth", s => s.Size[1], (s, v) => s with { Size = [s.Size[0], v, s.Size[2]] });
        AddLength("height", "Height", s => s.Size[2], (s, v) => s with { Size = [s.Size[0], s.Size[1], v] });
        AddControl("gh_inputs", "", styleInputs, _ => { });
        Button fromModel = ButtonRow.Button("Model block from file...", () => Bring(true));
        bring = [fromModel, ButtonRow.Button("Plan block from file...", () => Bring(false))];
        Fill(Table(), new TableRow(ButtonRow.Of(kind == ObjectKind.Annotation ? null : fromModel, bring[1])));
    }

    /// <summary>The choices of a block: none, and what the file holds.</summary>
    private ProfileChoice[] Choices() => [new ProfileChoice("", "(none)", []), .. BlockLibrary.Names(doc).Select(n => new ProfileChoice(n, n, []))];

    /// <summary>Choose a block for the model or for plans, for tests.</summary>
    internal void ChooseBlock(bool isModel, string name) => Type(isModel ? "model" : "plan", name);

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        // A style of Grasshopper hides most rows; another style has them again.
        ShowAll();
        base.ShowParts();
        Show("model", "Block for the model", kind != ObjectKind.Annotation);
        Show("plan", "Block for plans", true);
        Show("height", "Height", kind != ObjectKind.Annotation);
    }

    /// <summary>The inputs that a Grasshopper style sets for all its objects, with what their controls show, for tests.</summary>
    internal Dictionary<string, Control> StyleInputs { get; } = [];

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        styleInputs.Rows.Clear();
        StyleInputs.Clear();
        var gh = Chosen?.Grasshopper;
        Array.ForEach(bring, b => b.Visible = gh is null);
        if (gh is null)
        {
            Show("gh_inputs", "", false);
            return;
        }
        // The shape and its outline are those of the definition.
        HideAllBut("gh_inputs");
        Gh.GhStyleDialogs.ShowInputs(styleInputs, StyleInputs, gh, (input, value) =>
        {
            if (!IsLoading && Chosen is { Grasshopper: { } now } current)
            {
                Gh.GhStyle changed = now with { Inputs = [.. now.Inputs.Select(i => i.Name == input.Name ? i with { Value = value } : i)] };
                TryChange(current, Gh.GhStyleDialogs.Placed(doc, kind, current.Name, changed, current));
            }
        });
        Say($"Made from the Grasshopper file {gh.FileName}. Press Edit to change its other parameters.");
    }

    /// <inheritdoc/>
    protected override IStyle? Blank()
    {
        string? first = BlockLibrary.Names(doc).FirstOrDefault() ?? ImportFromFile();
        return first is null ? null : BlockLibrary.StyleOf(doc, kind, first, Draft.FreeName("New style"));
    }

    /// <summary>The style with other blocks. Its outline is that of the block that shows in 3D, else of the one for plans.</summary>
    private FurnitureStyle With(FurnitureStyle style, string? modelBlock, string? planBlock, bool isModel)
    {
        string? model = string.IsNullOrEmpty(modelBlock) ? null : modelBlock;
        string? plan = string.IsNullOrEmpty(planBlock) ? null : planBlock;
        BlockSource blocks = new(kind == ObjectKind.Annotation ? null : model, plan);
        if ((isModel ? model : plan ?? model) is not { } outline)
        {
            // Without a block there is nothing to measure. The core says that a style needs one.
            return style with { Blocks = blocks };
        }
        (double[] size, double[] origin) = BlockLibrary.Measure(doc, outline);
        return style with { Blocks = blocks, Size = kind == ObjectKind.Annotation ? [size[0], size[1], style.Size[2]] : size, Origin = origin };
    }

    private void Bring(bool isModel)
    {
        if (ImportFromFile() is not { } name)
        {
            return;
        }
        foreach (DropDown list in new[] { model, plan })
        {
            list.Items.Add(name, name);
        }
        (isModel ? model : plan).SelectedKey = name;
    }

    private string? ImportFromFile()
    {
        using OpenFileDialog open = new() { Title = "Bring in a file as a block", Filters = { new FileFilter("Rhino files", ".3dm") } };
        if (open.ShowDialog(this) != DialogResult.Ok)
        {
            return null;
        }
        try
        {
            string? name = BlockLibrary.Import(doc, open.FileName);
            Say(name is null ? "The file has nothing that can be a block." : "");
            return name;
        }
        catch (CoreException e)
        {
            Say(e.Message);
            return null;
        }
    }
}
