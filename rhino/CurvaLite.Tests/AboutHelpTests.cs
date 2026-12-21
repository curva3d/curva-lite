using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>About and Help, run hyphenated so that they print on the command line and open no window or browser.</summary>
public sealed class AboutHelpTests : RhinoTest
{
    [Test]
    public void AboutPrintsTheVersionAndTheLicence()
    {
        Assert.That(AboutFacts.Version, Is.EqualTo("0.1.3"));
        Type("-CurvaLiteAbout");
        Assert.That(History, Does.Contain("Curva Lite 0.1.3").And.Contain("GPL-3.0-or-later").And.Contain(AboutFacts.Website));
    }

    [Test]
    public void ThePlugInShowsTheCurvaLogo() =>
        Assert.That(typeof(CurvaLitePlugIn).Assembly.GetManifestResourceNames(), Does.Contain("CurvaLite.Curva.ico"));

    [Test]
    public void HelpPrintsTheAddressOfTheReadme()
    {
        Type("-CurvaLiteHelp");
        Assert.That(History, Does.Contain("https://github.com/curva3d/curva-lite#readme"));
    }
}
