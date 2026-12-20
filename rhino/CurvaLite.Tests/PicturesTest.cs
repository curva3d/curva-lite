using Eto.Forms;
using NUnit.Framework;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test that saves pictures to look at.</summary>
public abstract class PicturesTest : MembersTest
{
    private protected static string Folder
    {
        get
        {
            string? folder = System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
            if (string.IsNullOrEmpty(folder))
            {
                Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
            }
            return folder!;
        }
    }

    private protected static void Save(string name, string view, string mode) => OnRhino.Do(() =>
    {
        using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(
            new System.Drawing.Size(1400, 900), DisplayModeDescription.FindByName(mode));
        picture.Save(Path.Combine(Folder, name + ".png"));
    });

    private protected static void Picture(Form window, string name)
    {
        OnRhino.Do(window.Invalidate);
        Thread.Sleep(3000);
        OnRhino.Do(() =>
        {
            Draw(window.Content.ControlObject, Path.Combine(Folder, name));
            window.Close();
        });
    }

    /// <summary>A layout with a detail at 1:50, as it prints.</summary>
    private protected static void OnPaper(string name, BoundingBox box, Action<RhinoViewport>? prepare = null)
    {
        using System.Drawing.Bitmap picture = Paper(box.Center, 50, 150, prepare);
        picture.Save(Path.Combine(Folder, name));
    }

    /// <summary>Windows paints no window while the screen is off, so the contents draw themselves. The tests do not reference WPF.</summary>
    private protected static void Draw(dynamic element, string file)
    {
        static Type Of(string name) => AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "PresentationCore").GetType(name, true)!;
        dynamic format = Of("System.Windows.Media.PixelFormats").GetProperty("Pbgra32")!.GetValue(null)!;
        dynamic picture = Activator.CreateInstance(Of("System.Windows.Media.Imaging.RenderTargetBitmap"),
            (int)(element.ActualWidth * 1.5), (int)(element.ActualHeight * 1.5), 144.0, 144.0, format)!;
        picture.Render(element);
        dynamic encoder = Activator.CreateInstance(Of("System.Windows.Media.Imaging.PngBitmapEncoder"))!;
        Type source = Of("System.Windows.Media.Imaging.BitmapSource");
        encoder.Frames.Add((dynamic)Of("System.Windows.Media.Imaging.BitmapFrame").GetMethod("Create", [source])!.Invoke(null, [picture])!);
        using FileStream stream = System.IO.File.Create(file);
        encoder.Save(stream);
    }
}
