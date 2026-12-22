using System.Drawing;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The icons of the panels and pages, which are made as files because a Mac has no handles to icons.</summary>
public sealed class IconTests : RhinoTest
{
    [TestCase(16)]
    [TestCase(24)]
    [TestCase(48)]
    public void EveryKindHasASharpIconOfTheAskedSize(int size)
    {
        foreach (ObjectKind kind in Enum.GetValues<ObjectKind>())
        {
            (Size made, int filled, bool hasHandle) = OnRhino.Get(() =>
            {
                using Icon icon = Icons.Make(kind, new Size(size, size));
                using Bitmap picture = icon.ToBitmap();
                int count = Enumerable.Range(0, size * size).Count(i => picture.GetPixel(i % size, i / size).A > 128);
                return (icon.Size, count, icon.Handle != IntPtr.Zero);
            });
            Assert.That(made, Is.EqualTo(new Size(size, size)), kind.ToString());
            Assert.That(filled, Is.GreaterThan(size * size / 10).And.LessThan(size * size), kind.ToString());
            Assert.That(hasHandle, Is.True, kind.ToString());
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ThePanelsAndTheWaysOfMakingHaveADrawingInLightAndDark(bool dark)
    {
        string[] names = ["levels", "section", "table", "clashes", "insert", "plan-drawing", "fields", .. Enum.GetValues<WayIcon>().Select(WayIcons.FileOf)];
        Assert.That(names, Is.Unique);
        foreach (string name in names)
        {
            int filled = OnRhino.Get(() =>
            {
                using Bitmap picture = Icons.Picture(name, new Size(20, 20), dark);
                return Enumerable.Range(0, 400).Count(i => picture.GetPixel(i % 20, i / 20).A > 128);
            });
            Assert.That(filled, Is.GreaterThan(40), name);
        }
    }
}
