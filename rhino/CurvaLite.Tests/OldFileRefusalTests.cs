using System.Security.Cryptography;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>
/// Files saved by 0.1.5 (in Fixtures): one with a Grasshopper style is refused, with the reason, and is not changed;
/// a plain one opens as before. The fixtures themselves are never written; each test works on a copy.
/// </summary>
public sealed class OldFileRefusalTests : RhinoTest
{
    /// <summary>The fixture of that name, in the Fixtures folder beside this file.</summary>
    private static string Fixture(string name, [System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here)!, "Fixtures", name);

    private static string Scratch(string name) =>
        System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private static string Hash(string path) =>
        Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(path)));

    /// <summary>Open the copy as a file, and read its objects the way opening does. Answers the document.</summary>
    private static RhinoDoc Open(string path)
    {
        RhinoDoc? doc = OnRhino.Get(() => RhinoDoc.OpenHeadless(path));
        Assert.That(doc, Is.Not.Null, "Rhino opens the file");
        return doc!;
    }

    [TestCase("grasshopper-wall-015.3dm")]
    [TestCase("grasshopper-style-unused-015.3dm")]
    public void AFileWithAGrasshopperStyleIsRefusedAndNotChanged(string name)
    {
        string copy = Scratch(name);
        System.IO.File.Copy(Fixture(name), copy, overwrite: true);
        string before = Hash(copy);
        RhinoDoc doc = Open(copy);
        try
        {
            Action load = () => OnRhino.Do(() => Models.Read(doc));
            CoreException? error = Assert.Throws<CoreException>(load, name);
            Assert.That(error!.Message, Does.Contain("taken out of Curva Lite"), name);
            Assert.That(Hash(copy), Is.EqualTo(before), $"the file is not changed: {name}");
        }
        finally
        {
            OnRhino.Do(() => doc.Dispose());
        }
    }

    [Test]
    public void APlainFileFromVersion015OpensAsBefore()
    {
        string copy = Scratch("plain-015.3dm");
        System.IO.File.Copy(Fixture("plain-015.3dm"), copy, overwrite: true);
        string before = Hash(copy);
        RhinoDoc doc = Open(copy);
        try
        {
            Action load = () => OnRhino.Do(() => Models.Read(doc));
            Assert.DoesNotThrow(load, "a plain file opens");
            Assert.That(Hash(copy), Is.EqualTo(before), "the file is not changed by opening");
        }
        finally
        {
            OnRhino.Do(() => doc.Dispose());
        }
    }
}
