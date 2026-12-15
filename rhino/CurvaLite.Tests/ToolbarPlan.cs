using System.Xml.Linq;

namespace CurvaLite.Tests;

/// <summary>What the toolbar file beside the plug-in says.</summary>
internal sealed class ToolbarPlan
{
    public sealed record Macro(string Id, string Name, string Tip, string Script, XElement Light, XElement Dark)
    {
        /// <summary>The name of its command.</summary>
        public string Command => Script.Split(' ')[1].TrimStart('_');
    }

    public sealed record Button(string Bar, Macro Left, Macro? Right, string? Row);

    public static string File { get; } = Path.Combine(Path.GetDirectoryName(typeof(CurvaLitePlugIn).Assembly.Location)!, "CurvaLite.rui");

    public static ToolbarPlan Saved { get; } = new(XDocument.Load(File));

    private ToolbarPlan(XDocument file)
    {
        XElement root = file.Root!;
        Dictionary<string, XElement> icons = root.Element("icons")!.Elements().ToDictionary(Id);
        XElement Drawing(XElement macro, string look) => icons[macro.Attribute("bitmap_id")!.Value].Element(look)!.Elements().Single();
        Macros = root.Element("macros")!.Elements().ToDictionary(Id, m => new Macro(
            Id(m), Text(m, "text"), Text(m, "tooltip"), m.Element("script")!.Value, Drawing(m, "light"), Drawing(m, "dark")));
        Bars = root.Element("tool_bars")!.Elements().ToDictionary(Id, b => Text(b, "text"));
        Tabs = [.. root.Descendants("tool_bar_group_item").Select(t => t.Element("tool_bar_id")!.Value)];
        Buttons = [.. root.Descendants("tool_bar_item").Where(b => b.Attribute("button_style") is null).Select(b => new Button(
            Id(b.Parent!), Macros[b.Element("left_macro_id")!.Value],
            b.Element("right_macro_id") is { } right ? Macros[right.Value] : null, b.Element("link")?.Value))];
        MenuEntries = [.. root.Element("menus")!.Descendants("macro_id").Select(m => Macros[m.Value])];
        AllIds = [.. root.DescendantsAndSelf().Where(e => e.Attribute("guid") is not null).Select(Id)];
        FileId = Id(root);
    }

    public string FileId { get; }

    public Dictionary<string, Macro> Macros { get; }

    /// <summary>The names of the toolbars by their ID.</summary>
    public Dictionary<string, string> Bars { get; }

    /// <summary>The toolbars that are tabs of the group.</summary>
    public string[] Tabs { get; }

    public Button[] Buttons { get; }

    public Macro[] MenuEntries { get; }

    public string[] AllIds { get; }

    public Macro Named(string name) => Macros.Values.Single(m => m.Name == name);

    private static string Id(XElement element) => element.Attribute("guid")!.Value;

    private static string Text(XElement element, string name) => element.Element(name)!.Elements().Single().Value;
}
