using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;

namespace CurvaLite.UI;

/// <summary>A section line as a row of the panel.</summary>
internal sealed record SectionRow(Guid Id, string Reference, string Name, string Description, bool IsLive)
{
    public string Live => IsLive ? "✓" : "";

    /// <summary>The section lines of a document by reference, and which the active view shows.</summary>
    public static SectionRow[] Of(RhinoDoc doc)
    {
        if (Models.Find(doc) is not { } model)
        {
            return [];
        }
        Guid? live = doc.Views.ActiveView is { } view ? SectionViews.Live(doc, view.ActiveViewport)?.Record.Id : null;
        return [.. model.Core.Sections().Order.Select(id =>
        {
            JsonObject settings = model.Get(id)?.Record.Settings() ?? [];
            string Text(string key) => settings[key]?.GetValue<string>() ?? "";
            return new SectionRow(id, Text("reference"), Text("name"), Text("description"), id == live);
        })];
    }
}

/// <summary>The panel with the section lines of the document, and which of them the active view shows.</summary>
[Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a11")]
public sealed class SectionsPanel : Panel
{
    /// <summary>What the rows were made from. When it is another one, they are made again.</summary>
    private sealed record Source(uint Doc, int Revision, int Count, Guid? Live);

    private readonly GridView grid = new() { AllowMultipleSelection = false, ShowHeader = true };
    private readonly ObservableCollection<SectionRow> rows = [];
    private readonly Label message = new() { Wrap = WrapMode.Word, Height = 32 };
    private readonly ToggleButton live = new()
    {
        Text = "Live section",
        ToolTip = "Show the model cut at the selected section line in the active view",
    };

    private Source? source;
    private Guid[] selected = [];
    private bool isFollowing;

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public SectionsPanel()
    {
        MakeGrid();
        live.Click += (_, _) => ToggleLive();
        Content = new FittingPage(new TableLayout(
            ButtonRow.Flow(
                ButtonRow.Button("New", New, "Draw a section line"),
                ButtonRow.Button("Delete", Delete, "Delete the selected section line")),
            ButtonRow.Flow(
                ButtonRow.Button("Add jog", () => Jog("_SectionAddJog"), "Add a jog to the selected section line, at a click"),
                ButtonRow.Button("Remove jog", () => Jog("_SectionRemoveJog"), "Remove the jog nearest to a click")),
            ButtonRow.Flow(
                live, ButtonRow.Button("Align", Align, "Let the active view look straight at the section"),
                ButtonRow.Button("Set", Set, "Align, zoom to the section and turn the floor plan cut of the view off")),
            new TableRow(grid) { ScaleHeight = true },
            message)
        { Spacing = new Size(6, 6), Padding = new Padding(8) }, 240);
        Load += (_, _) =>
        {
            RhinoApp.Idle += Follow;
            Follow(this, EventArgs.Empty);
        };
        UnLoad += (_, _) => RhinoApp.Idle -= Follow;
    }

    /// <summary>What the panel shows, for tests.</summary>
    internal IReadOnlyList<SectionRow> Rows => rows;

    /// <summary>What the panel says below the list, for tests.</summary>
    internal string Message => message.Text;

    /// <summary>The selected row.</summary>
    internal SectionRow? Chosen => grid.SelectedItem as SectionRow;

    private static RhinoDoc? Doc => RhinoDoc.ActiveDoc;

    /// <summary>Show the list again when something changed it, and the row of the line that is selected in the model.</summary>
    internal void Follow(object? sender, EventArgs e)
    {
        if (Doc is not { } doc)
        {
            return;
        }
        DocumentModel? model = Models.Find(doc);
        Source now = new(doc.RuntimeSerialNumber, model?.Revision ?? 0, model?.Objects.Count ?? 0,
            doc.Views.ActiveView is { } view ? SectionViews.Live(doc, view.ActiveViewport)?.Record.Id : null);
        if (now != source)
        {
            source = now;
            Show(SectionRow.Of(doc), Chosen?.Id);
        }
        Guid[] inModel = [.. Lines(doc).Where(o => o.IsSelected(false) > 0).Select(o => o.Id)];
        if (!inModel.SequenceEqual(selected))
        {
            selected = inModel;
            if (inModel.Length == 1)
            {
                Mark(inModel[0]);
            }
        }
    }

    /// <summary>Select a row as the user does, or none when there is no such section.</summary>
    internal void Select(Guid id)
    {
        int index = rows.ToList().FindIndex(r => r.Id == id);
        if (index < 0)
        {
            grid.UnselectAll();
        }
        else
        {
            grid.SelectedRow = index;
        }
    }

    /// <summary>Run a jog command on the chosen line. Rhino has no way for a plug-in to add to the right-click menu of an object.</summary>
    internal void Jog(string command) => WithChosen((doc, row) =>
    {
        doc.Objects.UnselectAll();
        doc.Objects.Select(row.Id);
        RhinoApp.RunScript(command, false);
    });

    internal static void New() => RhinoApp.RunScript("_SectionLine", false);

    internal void Delete() => WithChosen((doc, row) => Drawings.SectionDeleting.Delete(doc, Models.Find(doc)!, [row.Id]));

    internal void ToggleLive() => WithView((doc, view, section) =>
        SectionViews.SetLive(view, SectionViews.Live(doc, view)?.Record.Id == section.Record.Id ? null : section.Record.Id));

    internal void Align() => WithView(SectionViews.Align);

    internal void Set() => WithView(SectionViews.Set);

    private void WithView(Action<RhinoDoc, RhinoViewport, Tracked> action) => WithChosen((doc, row) =>
    {
        if (doc.Views.ActiveView is not { } view || Models.Find(doc)?.Get(row.Id) is not { } section)
        {
            return;
        }
        if (view is RhinoPageView { PageIsActive: true })
        {
            message.Text = "Choose a view of the model first. This is a layout.";
            return;
        }
        action(doc, view.ActiveViewport, section);
        view.Redraw();
    });

    private void WithChosen(Action<RhinoDoc, SectionRow> action)
    {
        message.Text = "";
        if (Doc is not { } doc)
        {
            return;
        }
        if (Chosen is not { } row)
        {
            message.Text = "Select a section first.";
        }
        else
        {
            Guard.Run(() => action(doc, row), why => message.Text = why);
            Follow(this, EventArgs.Empty);
        }
        ShowLive();
    }

    private void Show(SectionRow[] now, Guid? chosen)
    {
        isFollowing = true;
        rows.Clear();
        foreach (SectionRow row in now)
        {
            rows.Add(row);
        }
        isFollowing = false;
        Mark(chosen ?? Guid.Empty);
    }

    /// <summary>Select a row without selecting its line in the model.</summary>
    private void Mark(Guid id)
    {
        isFollowing = true;
        Select(id);
        isFollowing = false;
        ShowLive();
    }

    private void ShowLive() => live.Checked = Chosen is { IsLive: true };

    /// <summary>Highlight the line of the chosen row in the model.</summary>
    private void Highlight()
    {
        ShowLive();
        if (isFollowing || Chosen is not { } row || Doc is not { } doc || Rhino.Commands.Command.InCommand())
        {
            return;
        }
        doc.Objects.UnselectAll();
        doc.Objects.Select(row.Id, true);
        selected = [row.Id];
        doc.Views.Redraw();
    }

    private static IEnumerable<RhinoObject> Lines(RhinoDoc doc) => Models.Find(doc) is not { } model ? []
        : doc.Objects.GetSelectedObjects(false, false).Where(o => model.Get(o.Id)?.Kind == ObjectKind.Section);

    private void MakeGrid()
    {
        grid.DataStore = rows;
        void Add(string title, System.Linq.Expressions.Expression<Func<SectionRow, string>> value, int width) => grid.Columns.Add(
            new() { HeaderText = title, DataCell = new TextBoxCell { Binding = Binding.Property(value) }, Width = width, Sortable = false });
        Add("Reference", r => r.Reference, 80);
        Add("Live", r => r.Live, 45);
        Add("Name", r => r.Name, 130);
        Add("Description", r => r.Description, 180);
        grid.SelectionChanged += (_, _) => Highlight();
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.Item is SectionRow)
            {
                ToggleLive();
            }
        };
    }
}
