using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CurvaLite.Core;

/// <summary>An error from the core: a sentence for the user.</summary>
public sealed class CoreException(string message) : Exception(message);

/// <summary>The two functions of the core: curvalite.dll, and libcurvalite.dylib on a Mac.</summary>
internal static class NativeCore
{
    private const string Library = "curvalite";

    [StructLayout(LayoutKind.Sequential)]
    private struct Text
    {
        public IntPtr Data;
        public nuint Length;
    }

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern Text curvalite_call(byte[] request, nuint length);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern void curvalite_free(Text text);

    /// <summary>The file of the core. The one for Mac works on both of its processors.</summary>
    public static string FileName { get; } = OperatingSystem.IsMacOS() ? "libcurvalite.dylib" : "curvalite.dll";

    /// <summary>The folder with the plug-in, the core and opo.</summary>
    public static string Folder { get; } =
        Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory;

    static NativeCore()
    {
        // Rhino does not look for native libraries in a plug-in's own folder.
        NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, _, _) =>
            name == Library ? NativeLibrary.Load(Path.Combine(Folder, FileName)) : IntPtr.Zero);
    }

    /// <summary>Send a request and give back its <c>ok</c> value.</summary>
    public static JsonElement Call(JsonObject request)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(request);
        Text text = curvalite_call(bytes, (nuint)bytes.Length);
        byte[] answer;
        try
        {
            answer = new byte[checked((int)text.Length)];
            Marshal.Copy(text.Data, answer, 0, answer.Length);
        }
        finally
        {
            curvalite_free(text);
        }
        JsonElement root = JsonDocument.Parse(answer).RootElement;
        if (root.TryGetProperty("ok", out JsonElement ok))
        {
            return ok;
        }
        throw new CoreException(root.GetProperty("error").GetString() ?? "Curva Lite could not do this.");
    }
}