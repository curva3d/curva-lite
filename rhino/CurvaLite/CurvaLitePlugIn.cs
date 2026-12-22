using System.Runtime.InteropServices;
using CurvaLite.Clashes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino.PlugIns;
using Rhino;
using Rhino.UI;

[assembly: Guid("6e0f6c0e-6d0b-4f43-9d0f-2b6e4f6a8c11")]
[assembly: PlugInDescription(DescriptionType.Organization, "Curva Lite contributors")]
[assembly: PlugInDescription(DescriptionType.WebSite, "https://github.com/curva3d/curva-lite")]
[assembly: PlugInDescription(DescriptionType.Icon, "CurvaLite.Curva.ico")]

namespace CurvaLite;

/// <summary>The plug-in. It loads with Rhino, because walls and doors must react to Rhino's own commands.</summary>
public sealed class CurvaLitePlugIn : PlugIn
{
    private readonly PickOnlyVisible pick = new();
    private readonly DoubleClicks doubleClicks = new();

    public CurvaLitePlugIn() => Instance = this;

    /// <summary>The loaded plug-in, for what is kept in its settings.</summary>
    internal static CurvaLitePlugIn? Instance { get; private set; }

    /// <inheritdoc/>
    public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

    /// <inheritdoc/>
    protected override LoadReturnCode OnLoad(ref string errorMessage)
    {
        try
        {
            // Any answer shows that the core is there and works.
            _ = CoreSession.Defaults;
        }
        catch (Exception e)
        {
            errorMessage = $"Curva Lite could not start, because {NativeCore.FileName} did not load: {e.Message}";
            return LoadReturnCode.ErrorShowDialog;
        }
        Watcher.Start();
        ClashService.Start();
        Handles.Start();
        Drawings.AutoUpdate.Start();
        new CutConduit().Enabled = true;
        new LevelMarks().Enabled = true;
        new ScaleSymbol().Enabled = true;
        new SpaceOutlines().Enabled = true;
        new BuildingOutlines().Enabled = true;
        new ReferencePlans().Enabled = true;
        new HiddenTags().Enabled = true;
        new PlanBlocks().Enabled = true;
        new PlanOnlyParts().Enabled = true;
        new InsertMarks().Enabled = true;
        new UprightGuides().Enabled = true;
        pick.Enabled = true;
        doubleClicks.Enabled = true;
        Panels.RegisterPanel(this, typeof(LevelsPanel), "Levels", Icons.Make("levels", new System.Drawing.Size(32, 32)), PanelType.System);
        Panels.RegisterPanel(this, typeof(SectionsPanel), "Sections", Icons.Make("section", new System.Drawing.Size(32, 32)), PanelType.System);
        Panels.RegisterPanel(this, typeof(TablesPanel), "Tables", Icons.Make("table", new System.Drawing.Size(32, 32)), PanelType.System);
        Panels.RegisterPanel(this, typeof(ClashesPanel), "Clashes", Icons.Make("clashes", new System.Drawing.Size(32, 32)), PanelType.System);
        Panels.RegisterPanel(this, typeof(InsertPanel), "Insert object", Icons.Make("insert", new System.Drawing.Size(32, 32)), PanelType.System);
        OurToolbar.ShowAfterUpdate(Settings);
        return LoadReturnCode.Success;
    }

    /// <inheritdoc/>
    protected override void OptionsDialogPages(List<OptionsDialogPage> pages) => pages.Add(new CurvaLiteOptionsPage());

    /// <inheritdoc/>
    protected override void DocumentPropertiesDialogPages(RhinoDoc doc, List<OptionsDialogPage> pages)
    {
        pages.Add(new DocumentLayersPage(doc));
        pages.Add(new DocumentFieldsPage(doc));
    }

    /// <inheritdoc/>
    protected override void ObjectPropertiesPages(ObjectPropertiesPageCollection collection)
    {
        foreach (ObjectKind kind in Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.Table or ObjectKind.OpeningElevation or ObjectKind.OwnProfile)))
        {
            collection.Add(new SettingsPage(kind));
        }
        collection.Add(new ConstraintsPage());
        collection.Add(new TablePage());
        collection.Add(new FieldsPage());
        collection.Add(new DrawingPage("plan"));
        collection.Add(new DrawingPage("section"));
        collection.Add(new DrawingPage("opening_elevation"));
    }
}