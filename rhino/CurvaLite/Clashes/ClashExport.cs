using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace CurvaLite.Clashes;

/// <summary>Writes the clashes of a test to a CSV or an XML file. The file does not change afterwards.</summary>
internal static class ClashExport
{
    /// <summary>The column titles, in both kinds of file.</summary>
    public const string Header = "Type,Volume / distance,Set A,Set B";

    /// <summary>Writes .xml as XML, and anything else as CSV. An empty list writes the titles only.</summary>
    public static void Write(string path, IReadOnlyList<Clash> clashes)
    {
        bool xml = string.Equals(Path.GetExtension(path), ".xml", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(path, xml ? Xml(clashes) : Csv(clashes), new UTF8Encoding(false));
    }

    public static string Csv(IReadOnlyList<Clash> clashes)
    {
        StringBuilder text = new();
        text.Append(Header).Append("\r\n");
        foreach (Clash clash in clashes)
        {
            text.Append(string.Join(",", Field(clash.Kind), Number(clash.Value), Field(clash.A.Name), Field(clash.B.Name))).Append("\r\n");
        }
        return text.ToString();
    }

    public static string Xml(IReadOnlyList<Clash> clashes)
    {
        XElement root = new("Clashes", clashes.Select(clash => new XElement("Clash",
            new XElement("Type", clash.Kind),
            new XElement("Volume_or_distance", Number(clash.Value)),
            new XElement("SetA", clash.A.Name),
            new XElement("SetB", clash.B.Name))));
        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + root.ToString();
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Field(string text) =>
        text.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
}
