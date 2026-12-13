# Runs the tests inside a Rhino of their own, with the Release build only.
#
# That Rhino keeps its settings apart from yours (its own "scheme"). Its list of plug-ins is NOT apart:
# loading a plug-in registers it in HKCU\Software\McNeel\Rhinoceros\8.0\Plug-Ins for every scheme. So this
# script removes the registrations of its two plug-ins before and after the run, but only when they point
# into this repository. While the tests run, a Rhino that you start yourself would load the plug-in too.
param(
    [string]$Where = '',
    [int]$Minutes = 20,
    # Also test the real clipboard. It replaces what you have copied.
    [switch]$Clipboard,
    # Test the plug-in that tools/package.ps1 put in dist\, instead of a new build.
    [switch]$Packaged,
    # Where the tests save pictures of what they see.
    [string]$Pictures = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$scheme = 'CurvaLiteTest'
$registry = 'HKCU:\Software\McNeel\Rhinoceros\8.0'
$plugins = [ordered]@{
    '6e0f6c0e-6d0b-4f43-9d0f-2b6e4f6a8c11' = "$root\rhino\CurvaLite\bin\Release\net8.0-windows\CurvaLite.rhp"
    'c0a1d5d4-6a0e-4c53-8a35-5d1f3a2f9e22' = "$root\rhino\CurvaLite.Tests\bin\Release\net8.0-windows\CurvaLite.Tests.rhp"
}

if ($Packaged) { $plugins['6e0f6c0e-6d0b-4f43-9d0f-2b6e4f6a8c11'] = "$root\dist\files\CurvaLite.rhp" }

Add-Type -Namespace CurvaLiteTest -Name Windows -MemberDefinition @"
private delegate bool Each(System.IntPtr window, System.IntPtr data);
[DllImport("user32.dll")] private static extern bool EnumWindows(Each each, System.IntPtr data);
[DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(System.IntPtr window, out uint process);
[DllImport("user32.dll")] private static extern bool IsWindowVisible(System.IntPtr window);
[DllImport("user32.dll")] private static extern bool IsWindowEnabled(System.IntPtr window);
[DllImport("user32.dll")] private static extern System.IntPtr GetWindow(System.IntPtr window, uint which);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(System.IntPtr window, System.Text.StringBuilder text, int length);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(System.IntPtr window, System.Text.StringBuilder text, int length);
// Title of a window that waits for an answer: a Windows dialog, or one whose owner is switched off.
public static string Dialog(int process) {
    string found = null;
    EnumWindows((window, data) => {
        uint of; GetWindowThreadProcessId(window, out of);
        if (of != process || !IsWindowVisible(window)) return true;
        var name = new System.Text.StringBuilder(64); GetClassName(window, name, 64);
        var owner = GetWindow(window, 4);
        if (name.ToString() != "#32770" && (owner == System.IntPtr.Zero || IsWindowEnabled(owner))) return true;
        var title = new System.Text.StringBuilder(256); GetWindowText(window, title, 256);
        found = title.ToString() + " [" + name + "]";
        return false;
    }, System.IntPtr.Zero);
    return found;
}
"@

# Removes our registrations, and fails when one points to somewhere else: that one is not ours to remove.
function Remove-Registration {
    foreach ($id in $plugins.Keys) {
        $key = "$registry\Plug-Ins\$id"
        if (-not (Test-Path $key)) { continue }
        $file = (Get-ItemProperty "$key\PlugIn" -ErrorAction Ignore).FileName
        if (-not $file) { $file = (Get-ItemProperty $key).FileName }
        # Rhino keeps the path as it was given, with either kind of slash.
        if ($file) { $file = $file.Replace('/', '\') }
        if (-not $file -or -not $file.StartsWith("$root\", 'OrdinalIgnoreCase')) {
            throw "Plug-in $id is registered from somewhere else ($file). The tests cannot run beside it."
        }
        Remove-Item $key -Recurse -Force
    }
}

& "$PSScriptRoot\build.ps1" -Configuration Release -Tests | Out-Host
Remove-Registration

# Rhino's script command cannot read a path with spaces.
$work = Join-Path $env:TEMP "curvalite-test-$PID"
New-Item -ItemType Directory $work | Out-Null
$short = (New-Object -ComObject Scripting.FileSystemObject).GetFolder($work).ShortPath
$list = ($plugins.Keys | ForEach-Object { "(u'$_', u'$($plugins[$_].Replace('\', '/'))')" }) -join ', '
[IO.File]::WriteAllText("$work\load.py", @"
# -*- coding: utf-8 -*-
import codecs, System, Rhino
PlugIn = Rhino.PlugIns.PlugIn
def load():
    for id, path in [$list]:
        # Loading the same ID twice makes Rhino show an error that waits for an answer.
        if PlugIn.Find(System.Guid(id)) is not None:
            return u'plug-in ' + id + u' was loaded already.'
        result = PlugIn.LoadPlugIn(path)[0]
        if result != Rhino.PlugIns.LoadPlugInResult.Success:
            return path + u' did not load: ' + result.ToString()
problem = load()
if problem:
    with codecs.open(u'$($short.Replace('\', '/'))/problem.txt', 'w', 'utf-8') as f:
        f.write(problem)
    Rhino.RhinoApp.Exit()
"@)

$env:CURVALITE_TEST_OUTPUT = "$work\output.txt"
$env:CURVALITE_TEST_WHERE = $Where
$env:CURVALITE_TEST_FOLDER = $short
$env:CURVALITE_TEST_CLIPBOARD = if ($Clipboard) { '1' } else { '' }
$env:CURVALITE_TEST_PICTURES = $Pictures
$problem = $null
$output = @()
try {
    $rhino = Start-Process 'C:\Program Files\Rhino 8\System\Rhino.exe' -PassThru -WindowStyle Minimized -ArgumentList `
        '/nosplash', "/scheme=$scheme", "/runscript=`"_-RunPythonScript $short\load.py`""
    # Without this, PowerShell does not know the exit code afterwards.
    $null = $rhino.Handle
    $end = (Get-Date).AddMinutes($Minutes)
    $since = $null
    while (-not $rhino.WaitForExit(1000)) {
        $dialog = [CurvaLiteTest.Windows]::Dialog($rhino.Id)
        if (-not $dialog) { $since = $null }
        elseif (-not $since) { $since = Get-Date }
        if ($since -and ((Get-Date) - $since).TotalSeconds -ge 15) { $problem = "a dialog stayed open: $dialog" }
        elseif ((Get-Date) -gt $end) { $problem = "Rhino did not finish in $Minutes minutes." }
        if ($problem) {
            Stop-Process -Id $rhino.Id -Force -Confirm:$false
            $rhino.WaitForExit()
        }
    }
    if (-not $problem -and $rhino.ExitCode) { $problem = "Rhino crashed (exit code $($rhino.ExitCode))." }
    if (Test-Path "$work\output.txt") { $output = @(Get-Content "$work\output.txt" -Encoding utf8) }
    if (Test-Path "$work\problem.txt") { $problem = Get-Content "$work\problem.txt" -Encoding utf8 }
    $output
}
finally {
    Remove-Item Env:CURVALITE_TEST_*
    Remove-Item $work -Recurse -Force
    # Rhino keeps a settings folder for every scheme, and each of its plug-ins a file.
    Get-ChildItem "$env:APPDATA\McNeel\Rhinoceros\8.0" -Recurse -Filter "*Scheme__$scheme*" | Remove-Item -Recurse -Force
    Remove-Item "$registry\Scheme: $scheme" -Recurse -Force -ErrorAction Ignore
    Remove-Registration
}
if ($problem) { "FAILED: $problem" }
if ($problem -or -not $output -or $output[-1] -ne 'Finished: 0') { exit 1 }