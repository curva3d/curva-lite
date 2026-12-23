using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using CurvaLite.UI;

namespace CurvaLite.Gh;

/// <summary>
/// The wizard that makes a style from a Grasshopper file, in four steps: the file, the name, the geometry and the parameters. It answers
/// the style, or null when it was cancelled.
/// </summary>
internal sealed class GhWizard : Dialog<GhStyle?>
{
    private const string Recent = "GrasshopperRecent";
    private static readonly string[] Editables = ["definition", "object", "style"];

    private readonly RhinoDoc doc;
    private readonly IReadOnlyCollection<string> usedNames;
    private readonly Panel page = new();
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 40 };
    private readonly ExamplePicture picture = new() { Height = 150, Width = 220 };
    private readonly Button back = new() { Text = "Back" };
    private readonly Button next = new() { Text = "Next" };
    private readonly TextBox nameBox = new();
    private readonly Label path = new() { Text = "No file yet." };
    private readonly bool isHosted;
    private readonly bool isAlongPath;
    private readonly bool hasThickness;

    private GhStyle? style;
    private readonly HashSet<string> ticked = [];
    private string? filter;
    private string name = "";
    private int step;

    /// <param name="document">The document the style is for.</param>
    /// <param name="kind">What the style is for, for its title.</param>
    /// <param name="existing">The style to edit, or null for a new one.</param>
    /// <param name="used">The names of the styles that exist already, apart from the one that is edited.</param>
    /// <param name="hosted">Whether it stands in a hole of a wall: a door, window or opening, which shows parts for plans and picks what makes the hole.</param>
    /// <param name="alongPath">Whether it runs along a path, so that its style says which curve input gets it.</param>
    public GhWizard(RhinoDoc document, string kind, (string Name, GhStyle Style)? existing, IReadOnlyCollection<string> used, bool hosted = false, bool alongPath = false, bool thickness = false)
    {
        (doc, usedNames, isHosted, isAlongPath, hasThickness) = (document, used, hosted, alongPath, thickness);
        Title = $"New {kind} style from a Grasshopper file";
        Padding = new Padding(12);
        MinimumSize = new Size(640, 420);
        back.Click += (_, _) => Back();
        next.Click += (_, _) => Next();
        Button cancel = new() { Text = "Cancel" };
        cancel.Click += (_, _) => Close(null);
        AbortButton = cancel;
        nameBox.TextChanged += (_, _) => name = nameBox.Text;
        Content = new TableLayout(
            new TableRow(new TableCell(picture), new TableCell(page, true)) { ScaleHeight = true },
            new TableRow(new TableCell(message, true)),
            new TableRow(new TableCell(ButtonRow.Of(null, back, next, cancel), true)))
        { Spacing = new Size(10, 8) };
        if (existing is { } old)
        {
            (name, style) = (old.Name, WithPoints(old.Style));
            nameBox.Text = name;
            Title = $"Edit the {kind} style “{old.Name}”";
            path.Text = old.Style.FileName;
        }
        ShowStep(0);
    }

    /// <summary>The step that is shown, from 1, for tests.</summary>
    internal int Step => step + 1;

    /// <summary>What it tells the user, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The style so far, for tests.</summary>
    internal GhStyle? Chosen => style;

    /// <summary>The picture, for tests.</summary>
    internal ExamplePicture Picture => picture;

    /// <summary>Whether Next works, for tests.</summary>
    internal bool CanGoOn => next.Enabled;

    /// <summary>The step 1 choice: read a file. The wizard goes on to the next step only when asked.</summary>
    internal void Open(string file)
    {
        message.Text = "";
        try
        {
            if (!GhLoader.IsInstalled)
            {
                throw new GhException("Grasshopper is needed for this style.");
            }
            GhLoader.Ensure();
            GhStyle read = GhReader.Read(Path.GetFileName(file), File.ReadAllBytes(file));
            read = isHosted ? read.ForHosted() : read;
            style = Merge(style, read);
            style = isAlongPath ? Link(style, hasThickness) : style;
            path.Text = file;
            name = name.Length > 0 ? name : Path.GetFileNameWithoutExtension(file);
            nameBox.Text = name;
            Remember(file);
            GhTrust.Grant(read);
            ShowPicture();
        }
        catch (GhException e)
        {
            Fail(e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FileNotFoundException)
        {
            Fail(e is FileNotFoundException or IOException ? "This file can't be read as a Grasshopper definition." : e.Message);
        }
        Sync();
    }

    internal void SetName(string text) => nameBox.Text = name = text;

    /// <summary>Change who edits an input; of every ticked row when it is one of them.</summary>
    internal void SetEditable(string input, string editable)
    {
        HashSet<string> names = ticked.Contains(input) ? [.. ticked] : [input];
        Change(s => s with { Inputs = [.. s.Inputs.Select(i => names.Contains(i.Name) ? i with { Editable = editable } : i)] });
        // Not while the list that was used is still busy, as its own page is made again.
        if (step == 3 && names.Count > 1)
        {
            Application.Instance.AsyncInvoke(() => ShowStep(3));
        }
    }

    /// <summary>Tick or clear a row of step 4, to change several at once.</summary>
    internal void Tick(string input, bool on)
    {
        if (on)
        {
            ticked.Add(input);
        }
        else
        {
            ticked.Remove(input);
        }
    }

    /// <summary>Show the parameters of one group of the file; null for all, and an empty name for those in none.</summary>
    internal void Filter(string? group)
    {
        filter = group;
        if (step == 3)
        {
            ShowStep(3);
        }
    }

    /// <summary>The point input that says where an object is put, or null for the origin of the file.</summary>
    internal void SetInsertPoint(string? point) => Change(s => s with { InsertPoint = point });

    /// <summary>The names of the rows that step 4 shows, for tests.</summary>
    internal IReadOnlyList<string> Rows => [.. (style?.Listed ?? []).Where(i => IsShown(i.Group)).Select(i => i.Name), .. (style?.Outputs ?? []).Where(o => IsShown(o.Group)).Select(o => o.Name)];

    private bool IsShown(string? group) => filter is null || (group ?? "") == filter;

    /// <summary>Give the style a value for an input.</summary>
    internal void SetValue(string input, JsonNode value) => Change(s => s with { Inputs = [.. s.Inputs.Select(i => i.Name == input ? i with { Value = value } : i)] });

    internal void SetPiece(string piece, bool model, bool preview, bool? plan = null) =>
        Change(s => s with { Pieces = [.. s.Pieces.Select(p => p.Name == piece ? p with { Model = model, Preview = preview, Plan = plan ?? p.Plan } : p)] });

    /// <summary>What makes the hole: the name of an output, or null for the box around all parts.</summary>
    internal void SetHole(string? output) => Change(s => s with { Hole = output is null ? null : new JsonObject { ["output"] = output } });

    /// <summary>The curve input that gets the path.</summary>
    internal void SetPath(string curve) => Change(s => s with { Path = curve });

    /// <summary>The number input that gets the height, or null when none does.</summary>
    internal void SetHeight(string? input) => Change(s => s with { Height = input });

    /// <summary>A new file starts with the inputs named Path and Height linked, or else the first curve as the path.</summary>
    /// <summary>The number input that gets the thickness of a wall, or null when none does.</summary>
    internal void SetThickness(string? input) => Change(s => s with { Thickness = input });

    internal static GhStyle Link(GhStyle s, bool thickness = false) => s with
    {
        Path = s.Path is { } path && s.Curves.Contains(path) ? path : s.Curves.FirstOrDefault(c => c == "Path") ?? s.Curves.FirstOrDefault(),
        Height = Number(s, s.Height, "Height"),
        Thickness = thickness ? Number(s, s.Thickness, "Thickness") : null,
    };

    /// <summary>The input that was chosen before when the file still has it, or else the number input of this name.</summary>
    private static string? Number(GhStyle s, string? chosen, string name) =>
        chosen is not null && s.Inputs.Any(i => i.Name == chosen) ? chosen : s.Inputs.FirstOrDefault(i => i.Name == name && !i.IsFlag && !i.IsList)?.Name;

    /// <summary>A style that is edited gets the curve and point inputs of its file again.</summary>
    private static GhStyle WithPoints(GhStyle s)
    {
        try
        {
            GhLoader.Ensure();
            GhStyle read = GhReader.Read(s.FileName, s.Bytes());
            return s with { Curves = read.Curves, Points = read.Points };
        }
        catch (GhException)
        {
            return s with { Curves = s.Path is { } path ? [path] : [], Points = s.InsertPoint is { } point ? [point] : [] };
        }
    }

    internal void SetShown(string output, bool shown) =>
        Change(s => s with { Outputs = [.. s.Outputs.Select(o => o.Name == output ? o with { Shown = shown } : o)] });

    /// <summary>Go to the next step, or say what is missing. The last step finishes.</summary>
    internal void Next()
    {
        message.Text = "";
        string? problem = Problem(step);
        if (problem is not null)
        {
            message.Text = problem;
            return;
        }
        if (step == 3)
        {
            Close(style);
            return;
        }
        ShowStep(step + 1);
    }

    internal void Back()
    {
        message.Text = "";
        if (step > 0)
        {
            ShowStep(step - 1);
        }
    }

    private string? Problem(int at) => at switch
    {
        0 when style is null => "Pick a Grasshopper file first.",
        0 when isAlongPath && style.Path is null => "The definition needs a curve input that gets the path.",
        1 when name.Trim().Length == 0 => "The style needs a name.",
        1 when usedNames.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase) => $"There is already a style named “{name.Trim()}”.",
        2 when style!.Parts.Any() && !style.Parts.Any(p => p.Preview) => "Tick at least one piece for Preview.",
        _ => null,
    };

    /// <summary>The name that was typed.</summary>
    internal string Name => name.Trim();

    private void Fail(string text)
    {
        message.Text = text;
        picture.Show([], "");
    }

    private void Change(Func<GhStyle, GhStyle> by)
    {
        if (style is not null)
        {
            style = by(style);
            ShowPicture();
        }
    }

    /// <summary>A file that was read again keeps what the user chose for the parameters that are still there.</summary>
    private static GhStyle Merge(GhStyle? old, GhStyle read)
    {
        if (old is null)
        {
            return read;
        }
        GhInput Same(GhInput i) => old.Inputs.FirstOrDefault(o => o.Name == i.Name && o.Kind == i.Kind) is { } o ? i with { Editable = o.Editable, Value = o.Value } : i;
        GhPiece Piece(GhPiece p) => old.Pieces.FirstOrDefault(o => o.Name == p.Name) ?? p;
        GhOutput Output(GhOutput p) => old.Outputs.FirstOrDefault(o => o.Name == p.Name) ?? p;
        return read with { InsertPoint = read.Points.Contains(old.InsertPoint) ? old.InsertPoint : null, Path = old.Path, Height = old.Height, Thickness = old.Thickness, Inputs = [.. read.Inputs.Select(Same)], Pieces = [.. read.Pieces.Select(Piece)], Outputs = [.. read.Outputs.Select(Output)], Hole = old.Hole };
    }

    /// <summary>Run the definition with the values of the style and draw what it made.</summary>
    private void ShowPicture()
    {
        if (style is null)
        {
            return;
        }
        try
        {
            Dictionary<string, JsonNode> values = style.Inputs.ToDictionary(i => i.Name, i => i.Editable == "definition" ? i.Default : i.OfStyle);
            string key = Convert.ToHexString(SHA1.HashData(style.Bytes())) + JsonSerializer.Serialize(values) + style.InsertPoint;
            if (!GhTrust.Allowed(style))
            {
                throw new GhException("This definition has not been allowed to run.");
            }
            GhResult result = GhPicture.Sample(key, style, values);
            picture.Show(GhPicture.Lines(result, style.Parts.Where(p => p.Preview).Select(p => p.Name)));
        }
        catch (GhException e)
        {
            picture.Show([], e.Message);
        }
    }

    private void ShowStep(int to)
    {
        step = to;
        page.Content = to switch
        {
            0 => FileStep(),
            1 => NameStep(),
            2 => GeometryStep(),
            _ => ParametersStep(),
        };
        next.Text = to == 3 ? "Finish" : "Next";
        Sync();
    }

    private void Sync()
    {
        back.Enabled = step > 0;
        next.Enabled = step > 0 || style is not null;
    }

    private Control FileStep()
    {
        Button browse = ButtonRow.Button("Browse…", () =>
        {
            using OpenFileDialog dialog = new() { Title = "Grasshopper definition", Filters = { new FileFilter("Grasshopper files", ".gh", ".ghx") } };
            if (dialog.ShowDialog(this) == DialogResult.Ok)
            {
                Open(dialog.FileName);
            }
        });
        DropDown recent = new();
        recent.Items.AddRange(Recents().Select(r => new ListItem { Text = r }));
        recent.SelectedIndexChanged += (_, _) => Open(recent.SelectedKey);
        return new TableLayout(
            Label("Pick the Grasshopper file that makes the shape. The inputs and outputs are read from it."),
            new TableRow(ButtonRow.Of(browse)), new TableRow(path), Label("Recent files"), new TableRow(recent), new TableRow()) { Spacing = new Size(6, 8) };
    }

    private Control NameStep()
    {
        DropDown units = new() { Enabled = false };
        units.Items.Add("Document unit");
        units.SelectedIndex = 0;
        // A path places what runs along it, so such a style has no insert point.
        DropDown insert = new() { Enabled = !isAlongPath && style?.Points.Length > 0 };
        insert.Items.Add(new ListItem { Text = "None", Key = "" });
        insert.Items.AddRange((isAlongPath ? [] : style?.Points ?? []).Select(p => new ListItem { Text = p, Key = p }));
        insert.SelectedKey = style?.InsertPoint ?? "";
        insert.SelectedKeyChanged += (_, _) => SetInsertPoint(insert.SelectedKey is "" or null ? null : insert.SelectedKey);
        TableLayout all = new(
            new TableRow(new Label { Text = "Style name" }, nameBox),
            new TableRow(new Label { Text = "Definition units" }, units),
            new TableRow(new Label { Text = "Insert point" }, insert)) { Spacing = new Size(6, 8) };
        if (isHosted && style is not null)
        {
            DropDown hole = new();
            hole.Items.Add(new ListItem { Text = "Auto", Key = "" });
            hole.Items.AddRange(style.Pieces.Select(p => p.Name).Concat(style.Outputs.Select(o => o.Name)).Select(n => new ListItem { Text = n, Key = n }));
            hole.SelectedKey = style.HoleOutput ?? "";
            hole.SelectedKeyChanged += (_, _) => SetHole(hole.SelectedKey is "" or null ? null : hole.SelectedKey);
            all.Rows.Add(new TableRow(new Label { Text = "Opening profile", ToolTip = "What is cut out of the wall: the box around all parts, or around one output of the definition, which is then no part" }, hole));
        }
        if (isAlongPath && style is not null)
        {
            DropDown path = new();
            path.Items.AddRange(style.Curves.Select(n => new ListItem { Text = n, Key = n }));
            path.SelectedKey = style.Path;
            path.SelectedKeyChanged += (_, _) => SetPath(path.SelectedKey ?? "");
            all.Rows.Add(new TableRow(new Label { Text = "Path curve", ToolTip = "The curve input that gets the line that the object runs along" }, path));
            all.Rows.Add(new TableRow(new Label { Text = "Height", ToolTip = "The number input that gets the height of the object" }, NumberList(style, style.Height, SetHeight)));
            if (hasThickness)
            {
                all.Rows.Add(new TableRow(new Label { Text = "Thickness", ToolTip = "The number input that gets the thickness of the wall" }, NumberList(style, style.Thickness, SetThickness)));
            }
        }
        all.Rows.Add(new TableRow());
        return all;
    }

    /// <summary>A list of the number inputs, or None, for a value that the object tells the definition.</summary>
    private static DropDown NumberList(GhStyle style, string? chosen, Action<string?> set)
    {
        DropDown list = new();
        list.Items.Add(new ListItem { Text = "None", Key = "" });
        list.Items.AddRange(style.Inputs.Where(i => !i.IsFlag && !i.IsList && !i.IsByName).Select(i => new ListItem { Text = i.Name, Key = i.Name }));
        list.SelectedKey = chosen ?? "";
        list.SelectedKeyChanged += (_, _) => set(list.SelectedKey is "" or null ? null : list.SelectedKey);
        return list;
    }

    private Control GeometryStep()
    {
        TableLayout all = new() { Spacing = new Size(10, 4) };
        all.Rows.Add(new TableRow(new Label { Text = "Name" }, new Label { Text = "Model" }, new Label { Text = "Plan" }, new Label { Text = "Preview" }));
        foreach (GhPiece piece in style?.Parts ?? [])
        {
            CheckBox model = new() { Checked = piece.Model }, preview = new() { Checked = piece.Preview };
            CheckBox plan = new() { Checked = piece.Plan, Enabled = isHosted, ToolTip = isHosted ? "Show in floor plans" : "Plan geometry comes in a later version." };
            void Set() => SetPiece(piece.Name, model.Checked == true, preview.Checked == true, isHosted ? plan.Checked == true : null);
            plan.CheckedChanged += (_, _) => Set();
            model.CheckedChanged += (_, _) => Set();
            preview.CheckedChanged += (_, _) => Set();
            all.Rows.Add(new TableRow(new Label { Text = piece.Name }, model, plan, preview));
        }
        all.Rows.Add(new TableRow());
        return all;
    }

    private Control ParametersStep()
    {
        TableLayout all = new() { Spacing = new Size(10, 4) };
        string[] groups = [.. (style?.Listed.Select(i => i.Group) ?? []).Concat(style?.Outputs.Select(o => o.Group) ?? []).OfType<string>().Distinct().Order()];
        if (groups.Length > 0)
        {
            DropDown by = new();
            by.Items.Add(new ListItem { Text = "<All>", Key = "*" });
            by.Items.Add(new ListItem { Text = "<Ungrouped>", Key = "" });
            by.Items.AddRange(groups.Select(g => new ListItem { Text = g, Key = "=" + g }));
            by.SelectedKey = filter switch { null => "*", "" => "", _ => "=" + filter };
            // Not while the list is still busy, as its own page is made again.
            by.SelectedKeyChanged += (_, _) => Application.Instance.AsyncInvoke(() => Filter(by.SelectedKey is "*" ? null : by.SelectedKey is "" or null ? "" : by.SelectedKey[1..]));
            all.Rows.Add(new TableRow(new Label(), new Label { Text = "Filter by" }, by));
        }
        all.Rows.Add(new TableRow(new Label(), new Label { Text = "Name" }, new Label { Text = "Editable by" }, new Label { Text = "Default" }, new Label { Text = "Type" }));
        foreach (GhInput input in (style?.Listed ?? []).Where(i => IsShown(i.Group)))
        {
            CheckBox row = new() { Checked = ticked.Contains(input.Name), ToolTip = "Tick rows to change them together" };
            row.CheckedChanged += (_, _) => Tick(input.Name, row.Checked == true);
            DropDown by = new();
            by.Items.AddRange(Editables.Select(e => new ListItem { Text = char.ToUpperInvariant(e[0]) + e[1..], Key = e }));
            by.SelectedKey = input.Editable;
            by.SelectedKeyChanged += (_, _) => SetEditable(input.Name, by.SelectedKey);
            all.Rows.Add(new TableRow(row, new Label { Text = input.Name }, by, ValueEditor(input), new Label { Text = input.Kind }));
        }
        foreach (GhOutput output in (style?.Outputs ?? []).Where(o => IsShown(o.Group)))
        {
            DropDown shown = new();
            shown.Items.Add(new ListItem { Text = "None", Key = "none" });
            shown.Items.Add(new ListItem { Text = "Object", Key = "object" });
            shown.SelectedKey = output.Shown ? "object" : "none";
            shown.SelectedKeyChanged += (_, _) => SetShown(output.Name, shown.SelectedKey == "object");
            all.Rows.Add(new TableRow(new Label(), new Label { Text = output.Name }, new Label { Text = "Visibility" }, shown, new Label { Text = "number" }));
        }
        all.Rows.Add(new TableRow());
        return all;
    }

    private Control ValueEditor(GhInput input) => GhEditors.Make(input, input.OfStyle, v => SetValue(input.Name, v));

    private static TableRow Label(string text) => new(new Label { Text = text, Wrap = WrapMode.Word });

    private static IEnumerable<string> Recents() => CurvaLitePlugIn.Instance?.Settings.GetStringList(Recent, []) ?? [];

    private static void Remember(string file)
    {
        if (CurvaLitePlugIn.Instance is { } plugIn)
        {
            plugIn.Settings.SetStringList(Recent, [file, .. plugIn.Settings.GetStringList(Recent, []).Where(r => r != file).Take(7)]);
        }
    }
}
