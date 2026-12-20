using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>A small window with the version, the Rhino version, the licence and the website. OK or Esc closes it.</summary>
internal sealed class AboutWindow : Dialog
{
    public AboutWindow()
    {
        Title = "About Curva Lite";
        Resizable = false;
        Padding = 16;
        Button ok = new() { Text = "OK" };
        ok.Click += (_, _) => Close();
        LinkButton website = new() { Text = AboutFacts.Website };
        website.Click += (_, _) => OpenWebsite();
        DefaultButton = ok;
        AbortButton = ok;
        Content = new TableLayout
        {
            Spacing = new Eto.Drawing.Size(0, 6),
            Rows =
            {
                new Label { Text = $"Curva Lite {AboutFacts.Version}", Font = new Eto.Drawing.Font(Eto.Drawing.SystemFont.Bold, 14) },
                new Label { Text = $"Rhino {AboutFacts.RhinoVersion}" },
                new Label { Text = $"Licence: {AboutFacts.Licence}" },
                website,
                new TableRow { Cells = { new TableCell { ScaleWidth = true }, new TableCell(ok) } },
            },
        };
    }

    private static void OpenWebsite()
    {
        try
        {
            AboutFacts.Open(AboutFacts.Website);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"The browser could not open {AboutFacts.Website}.", MessageBoxType.Warning);
        }
    }
}
