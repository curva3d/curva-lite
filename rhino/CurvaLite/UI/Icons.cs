using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rhino.Runtime;
using Rhino.UI;

// Microsoft's System.Drawing is for Windows only. Rhino for Mac brings its own, which should draw these too:
// https://discourse.mcneel.com/t/system-drawing-common-not-compatible-with-macos-anymore/166565
#pragma warning disable CA1416

namespace CurvaLite.UI;

/// <summary>The drawings of the toolbar, for the panels, pages and windows. Rhino makes a picture of them at the size that is needed.</summary>
internal static class Icons
{
    /// <summary>What each colour of the drawings becomes on a dark background.</summary>
    private static readonly Lazy<Dictionary<string, string>> Dark = new(() => JsonSerializer.Deserialize<Dictionary<string, string>>(Read("colours.json"))!);

    public static Icon Make(ObjectKind kind, Size size) => Make(NameOf(kind), size);

    /// <summary>The icon of a panel or a page, by the name of its file in rhino/toolbar/icons.</summary>
    public static Icon Make(string name, Size size)
    {
        try
        {
            using Bitmap picture = Picture(name, new(Math.Max(size.Width, 16), Math.Max(size.Height, 16)), HostUtils.RunningInDarkMode);
            using MemoryStream file = new(IconFile(picture.Size, Png(picture)));
            return new Icon(file);
        }
        catch (Exception) when (!OperatingSystem.IsWindows())
        {
            // Nobody has tried this on a Mac yet. A panel without its icon is better than a plug-in that does not load.
            return null!;
        }
    }

    public static Bitmap Picture(string name, Size size, bool dark)
    {
        string svg = Read(name + ".svg");
        if (dark)
        {
            svg = Regex.Replace(svg, "#[0-9a-f]{6}", m => Dark.Value[m.Value]);
        }
        return DrawingUtilities.BitmapFromSvg(svg, size.Width, size.Height, false);
    }

    public static byte[] Png(Bitmap picture)
    {
        using MemoryStream png = new();
        picture.Save(png, ImageFormat.Png);
        return png.ToArray();
    }

    /// <summary>CurtainWall is drawn in curtain-wall.svg, and so on.</summary>
    private static string NameOf(ObjectKind kind) => kind == ObjectKind.OwnProfile
        ? "profile"
        : Regex.Replace(kind.ToString(), "(?<=[a-z])(?=[A-Z])", "-").ToLowerInvariant();

    private static string Read(string file)
    {
        using Stream stream = typeof(Icons).Assembly.GetManifestResourceStream("CurvaLite.Icons." + file)
            ?? throw new FileNotFoundException($"The plug-in has no drawing {file}.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    /// <summary>An .ico file with one picture. The usual way, a handle to an icon, is there on Windows only.</summary>
    private static byte[] IconFile(Size size, byte[] png)
    {
        const int Header = 22;
        byte[] file = new byte[Header + png.Length];
        // An icon file (1) with one picture, its width and height (0 means 256), one colour plane and 32 bits for a pixel.
        (file[2], file[4], file[6], file[7], file[10], file[12]) = (1, 1, (byte)size.Width, (byte)size.Height, 1, 32);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), png.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), Header);
        png.CopyTo(file, Header);
        return file;
    }
}