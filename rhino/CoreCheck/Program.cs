using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;

// Ask for the starting values, open a model with the OPO objects, and let the core refuse something.
JsonElement defaults = NativeCore.Call(new JsonObject { ["do"] = "defaults" });
long session = NativeCore.Call(new JsonObject { ["do"] = "open", ["objects"] = Path.Combine(NativeCore.Folder, "opo") }).GetInt64();
try
{
    NativeCore.Call(new JsonObject { ["do"] = "nothing we know" });
    Console.Error.WriteLine("The core accepted a request that does not exist.");
    return 1;
}
catch (CoreException e)
{
    Console.WriteLine($"{NativeCore.FileName} works on {RuntimeInformation.RuntimeIdentifier}: {defaults.EnumerateObject().Count()} starting values, model {session}. It refuses with: {e.Message}");
    return 0;
}
