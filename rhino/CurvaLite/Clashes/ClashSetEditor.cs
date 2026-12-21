using CurvaLite.UI;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Clashes;

/// <summary>
/// The controls of one side of a test: All objects or Manual selection, the picks, and the filters. Each change is
/// handed to the dialog, which saves it.
/// </summary>
internal sealed class ClashSetEditor
{
    private readonly RhinoDoc doc;
    private readonly Action<Func<ClashSet, ClashSet>> change;
    private readonly Func<ClashSet> current;
    private readonly RadioButton all = new() { Text = "All objects" };
    private readonly RadioButton manual;
    private readonly Button pick = new() { Text = "Select objects", ToolTip = "Click objects in Rhino. Enter ends the pick and replaces the earlier picks" };
    private readonly Button clear = new() { Text = "Clear selection" };
    private readonly Button filters = new() { Text = "Add/Edit Filters" };
    private readonly Label summary = new() { Wrap = WrapMode.Word };
    private bool loading;

    /// <param name="doc">The document whose objects are picked.</param>
    /// <param name="title">Set A or Set B.</param>
    /// <param name="change">Saves a change of this side.</param>
    /// <param name="current">What this side holds now.</param>
    public ClashSetEditor(RhinoDoc doc, string title, Action<Func<ClashSet, ClashSet>> change, Func<ClashSet> current)
    {
        this.doc = doc;
        this.change = change;
        this.current = current;
        manual = new RadioButton(all) { Text = "Manual selection" };
        all.CheckedChanged += (_, _) => Choose(true);
        manual.CheckedChanged += (_, _) => Choose(false);
        pick.Click += (_, _) => PickObjects();
        clear.Click += (_, _) => change(s => s with { Picked = [] });
        filters.Click += (_, _) => EditFilters();
        View = new GroupBox
        {
            Text = title,
            Content = new TableLayout(
                all, manual,
                ButtonRow.Flow(pick, clear, filters),
                summary)
            { Spacing = new Eto.Drawing.Size(4, 4) },
        };
    }

    /// <summary>The group box to put on the dialog.</summary>
    public GroupBox View { get; }

    /// <summary>Show a set in the controls, without saving anything.</summary>
    public void Show(ClashSet set)
    {
        loading = true;
        all.Checked = set.AllObjects;
        manual.Checked = !set.AllObjects;
        pick.Enabled = clear.Enabled = !set.AllObjects;
        summary.Text = $"{set.Picked.Count} picked. {Describe(set)}";
        loading = false;
    }

    private void Choose(bool allObjects)
    {
        if (!loading && (allObjects ? all.Checked : manual.Checked))
        {
            change(s => s with { AllObjects = allObjects });
        }
    }

    /// <summary>Click objects in Rhino until Enter. The dialog stays open; Rhino waits for the pick.</summary>
    private void PickObjects()
    {
        using GetObject get = new() { SubObjectSelect = false, GroupSelect = false };
        get.SetCommandPrompt("Select objects for the clash set. Enter ends");
        if (get.GetMultiple(1, 0) is not (GetResult.Object or GetResult.Nothing) || get.ObjectCount == 0)
        {
            return;
        }
        List<Guid> ids = [];
        for (int i = 0; i < get.ObjectCount; i++)
        {
            if (get.Object(i).Object() is RhinoObject item)
            {
                ids.Add(item.Id);
            }
        }
        change(s => s with { Picked = ids });
    }

    private void EditFilters()
    {
        ClashFilterDialog dialog = new(doc, current());
        dialog.ShowModal();
        if (dialog.Accepted)
        {
            (List<string> types, List<string> layers, List<string> levels) = dialog.Chosen;
            change(s => s with { Types = types, Layers = layers, Levels = levels });
        }
    }

    /// <summary>For the user: how many filters are on, and which.</summary>
    public static string Describe(ClashSet set)
    {
        List<string> on = [];
        if (set.Types.Count > 0)
        {
            on.Add("type");
        }
        if (set.Layers.Count > 0)
        {
            on.Add("layer");
        }
        if (set.Levels.Count > 0)
        {
            on.Add("level");
        }
        return on.Count == 0 ? "No filter." : $"Filter by {string.Join(", ", on)}.";
    }
}
