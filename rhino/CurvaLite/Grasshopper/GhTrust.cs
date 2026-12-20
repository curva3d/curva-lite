using System.Security.Cryptography;
using Rhino.UI;

namespace CurvaLite.Gh;

/// <summary>
/// A definition can hold scripts, which run on this PC with everything the user may do. So a definition that came from somebody
/// else is never run, not even for a preview, before the user said yes to exactly that definition. The answer belongs to the SHA-256 of
/// the definition, not to a path or a document: a changed definition, or another one under the same name, asks again. A yes is
/// kept in the plug-in's settings on this PC, never in a file, so a sender cannot give it. A no is kept for the Rhino session only.
/// </summary>
internal static class GhTrust
{
    private const string Key = "GrasshopperTrusted";
    private static readonly Dictionary<string, bool> Answers = [];

    /// <summary>How the question is asked. Tests replace it.</summary>
    internal static Func<string, bool> Ask { get; set; } = text =>
        Dialogs.ShowMessage(text, "Curva Lite and Grasshopper", ShowMessageButton.YesNo, ShowMessageIcon.Warning) == ShowMessageResult.Yes;

    /// <summary>How often the question was asked, for tests.</summary>
    internal static int Asked { get; private set; }

    /// <summary>The SHA-256 of a definition, as hexadecimal text.</summary>
    internal static string Hash(GhStyle style) => Convert.ToHexString(SHA256.HashData(style.Bytes()));

    private static List<string> Saved() => [.. CurvaLitePlugIn.Instance!.Settings.GetStringList(Key, [])];

    /// <summary>The user chose this definition (a file picked in the wizard): it may run, here and in later sessions.</summary>
    public static void Grant(GhStyle style)
    {
        string hash = Hash(style);
        Answers[hash] = true;
        Remember(hash);
    }

    /// <summary>Forget what was said, in this session and in the settings, for tests.</summary>
    internal static void Reset()
    {
        ForgetSession();
        CurvaLitePlugIn.Instance!.Settings.SetStringList(Key, []);
    }

    /// <summary>Forget only what was said in this session, for tests: what the settings keep stays.</summary>
    internal static void ForgetSession()
    {
        Answers.Clear();
        Asked = 0;
    }

    /// <summary>Whether this definition may run now. It never asks.</summary>
    public static bool IsTrusted(GhStyle style)
    {
        string hash = Hash(style);
        if (Answers.TryGetValue(hash, out bool known))
        {
            return known;
        }
        return Saved().Contains(hash, StringComparer.OrdinalIgnoreCase) && (Answers[hash] = true);
    }

    /// <summary>Whether this definition may run. It asks the first time that it is met, and then not again in this session.</summary>
    public static bool Allowed(GhStyle style)
    {
        if (IsTrusted(style) || Answers.ContainsKey(Hash(style)))
        {
            return IsTrusted(style);
        }
        Asked++;
        bool yes = Ask(
            $"This model has objects whose shape is made by the Grasshopper definition “{style.FileName}”.\n\n"
            + "A definition can contain scripts (C# or Python). Running it runs those scripts on this computer, "
            + "and they can do anything that you can do.\n\n"
            + "Run this definition? Choose Yes only if you trust whoever made this file. "
            + "Choose No to keep the shapes that the file already has.");
        string hash = Hash(style);
        Answers[hash] = yes;
        if (yes)
        {
            Remember(hash);
        }
        return yes;
    }

    private static void Remember(string hash)
    {
        List<string> saved = Saved();
        if (!saved.Contains(hash, StringComparer.OrdinalIgnoreCase))
        {
            saved.Add(hash);
            CurvaLitePlugIn.Instance!.Settings.SetStringList(Key, [.. saved]);
        }
    }
}