# Runs the tests inside a Rhino of their own, with the Release build only. A Curva Lite that is installed
# in your own Rhino is left alone:
#
# - The test Rhino gets an empty user folder, so it does not see your packages or your settings. Only the
#   folder with your Rhino licence is linked into it, because Rhino does not start without one. Rhino
#   refreshes cloudzoo.json and cloudzoo_avatar_version.txt in it.
# - It tests a copy of the plug-in with another ID. Rhino lists plug-ins by ID in the registry
#   (HKCU\Software\McNeel\Rhinoceros\8.0\Plug-Ins), and that list is the same for every Rhino of this user.
#   The entries of the test are removed as soon as they appear, so that a Rhino you start does not load it.
param(
    [string]$Where = '',
    [int]$Minutes = 20,
    # Also test the real clipboard. It replaces what you have copied.
    [switch]$Clipboard,
    # Test the package that tools/package.ps1 made, instead of a new build. It is unpacked to where the Package
    # Manager puts packages, in the user folder of the test, and Rhino finds it there by itself.
    [switch]$Packaged,
    # The folder with that package, when it is not dist.
    [string]$PackageFolder = '',
    # Where the tests save pictures of what they see.
    [string]$Pictures = '',
    # Show the window of the test Rhino, as a user has it. Otherwise it is minimised and does not draw its views. The
    # click and speed tests have to pass both ways. The window does not take the focus.
    [switch]$Shown
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$registry = 'HKCU:\Software\McNeel\Rhinoceros\8.0'
$realId = '6e0f6c0e-6d0b-4f43-9d0f-2b6e4f6a8c11'
$testsBuiltId = 'c0a1d5d4-6a0e-4c53-8a35-5d1f3a2f9e22'
# Two test Rhinos can run side by side, each with settings and plug-in IDs of its own. The ends of the IDs differ.
$places = @(
    @{ Turn = 'Local\CurvaLiteTestRhino'; Scheme = 'CurvaLiteTest'; Plugin = '7d2b9a54-3c1e-4e8a-b7f6-91c05e2d4a33'; Tests = $testsBuiltId },
    @{ Turn = 'Local\CurvaLiteTestRhino2'; Scheme = 'CurvaLiteTest2'; Plugin = '7d2b9a54-3c1e-4e8a-b7f6-91c05e2d4a34'; Tests = 'c0a1d5d4-6a0e-4c53-8a35-5d1f3a2f9e23' }
)
$workName = 'curvalite-test-'
if (-not $PackageFolder) { $PackageFolder = "$root\dist" }
$source = "$root\rhino\CurvaLite\bin\Release\net8.0"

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

# Gives a plug-in another ID. Nothing else in it changes.
function Set-PlugInId([string]$file, [string]$from, [string]$to) {
    $latin = [Text.Encoding]::GetEncoding(28591)
    $text = $latin.GetString([IO.File]::ReadAllBytes($file))
    if ([regex]::Matches($text, $from).Count -ne 1) { throw "The plug-in ID is not in $file exactly once." }
    [IO.File]::WriteAllBytes($file, $latin.GetBytes($text.Replace($from, $to)))
}

# Copies the plug-in and gives the copy the ID for tests.
function Copy-PlugIn([string]$to) {
    if ($Packaged) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($package, $to)
    }
    else { Copy-Item $source $to -Recurse }
    Set-PlugInId "$to\CurvaLite.rhp" $realId $testId
}

# Removes the registrations of the tests, and fails when one points to somewhere else.
function Remove-Registration {
    foreach ($id in $testId, $testsId) {
        $key = "$registry\Plug-Ins\$id"
        if (-not (Test-Path $key)) { continue }
        $file = (Get-ItemProperty "$key\PlugIn" -ErrorAction Ignore).FileName
        if (-not $file) { $file = (Get-ItemProperty $key -ErrorAction Ignore).FileName }
        # Rhino first makes the key and then fills it.
        if (-not $file) { continue }
        if (-not $file.Contains($workName)) {
            throw "Plug-in $id is registered from somewhere else ($file). The tests cannot run beside it."
        }
        Remove-Item $key -Recurse -Force -ErrorAction Ignore
    }
}

& "$PSScriptRoot\build.ps1" -Configuration Release -Tests | Out-Host
# Two test Rhinos at a time, also from other copies of the repository. A run of every test, or of one that measures time,
# takes both places, always the first one first, so that nothing else runs beside it and no two runs wait for each other.
$turns = @($places | ForEach-Object { New-Object Threading.Mutex $false, $_.Turn })
$isAlone = -not $Where -or $Where -match 'Speed|Redraw'
$place = 0
if ($isAlone) {
    foreach ($t in $turns) { try { $null = $t.WaitOne() } catch [Threading.AbandonedMutexException] { } }
}
else {
    try { $place = [Threading.WaitHandle]::WaitAny([Threading.WaitHandle[]]$turns) }
    catch [Threading.AbandonedMutexException] {
        $e = $_.Exception
        while ($e -isnot [Threading.AbandonedMutexException]) { $e = $e.InnerException }
        $place = $e.MutexIndex
    }
}
$held = if ($isAlone) { $turns } else { , $turns[$place] }
$scheme = $places[$place].Scheme
$testId = $places[$place].Plugin
$testsId = $places[$place].Tests
Remove-Registration

# A run that was killed leaves its link to the licence folder in Temp. Remove only the link: whoever cleans
# up Temp later could otherwise delete the licence through it.
Get-ChildItem $env:TEMP -Directory -Filter "$workName*" | ForEach-Object {
    $old = "$($_.FullName)\user\AppData\Roaming\McNeel\Rhinoceros\6.0\License Manager"
    $running = Get-Process -Id $_.Name.Substring($workName.Length) -ErrorAction Ignore
    if (-not $running -and (Test-Path $old)) { [IO.Directory]::Delete($old) }
}

# Rhino's script command cannot read a path with spaces.
$work = Join-Path $env:TEMP "$workName$PID"
New-Item -ItemType Directory $work, "$work\user\AppData\Roaming", "$work\user\AppData\Local", "$work\user\Desktop", "$work\user\Documents" | Out-Null
$plugin = 'plugin'
if ($Packaged) {
    $version = ([xml](Get-Content "$root\rhino\Directory.Build.props")).Project.PropertyGroup.Version
    # The newest one, for Windows alone or for Windows and Mac.
    $package = Get-ChildItem "$PackageFolder\curvalite-$version-rh8-*.yak" | Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
    if (-not $package) { throw "There is no package of version $version in $PackageFolder." }
    $installed = 'user\AppData\Roaming\McNeel\Rhinoceros\packages\8.0\curvalite'
    New-Item -ItemType Directory "$work\$installed" | Out-Null
    # The Package Manager writes here which version is the installed one.
    [IO.File]::WriteAllText("$work\$installed\manifest.txt", $version)
    $plugin = "$installed\$version"
}
Copy-PlugIn "$work\$plugin"
$licence = "$env:APPDATA\McNeel\Rhinoceros\6.0\License Manager"
$link = "$work\user\AppData\Roaming\McNeel\Rhinoceros\6.0\License Manager"
if (Test-Path $licence) {
    New-Item -ItemType Directory (Split-Path $link) | Out-Null
    New-Item -ItemType Junction -Path $link -Target $licence | Out-Null
}
$short = (New-Object -ComObject Scripting.FileSystemObject).GetFolder($work).ShortPath
$long = (Get-Item $work).FullName.Replace('\', '/')
$tests = "$root\rhino\CurvaLite.Tests\bin\Release\net8.0"
Copy-Item $tests "$work\tests" -Recurse
if ($testsId -ne $testsBuiltId) { Set-PlugInId "$work\tests\CurvaLite.Tests.rhp" $testsBuiltId $testsId }
# Rhino has to find a package by itself.
$list = if ($Packaged) { '' } else { "(u'$testId', u'$long/plugin/CurvaLite.rhp'), " }
$list += "(u'$testsId', u'$long/tests/CurvaLite.Tests.rhp'),"
[IO.File]::WriteAllText("$work\load.py", @"
# -*- coding: utf-8 -*-
import codecs, System, Rhino
PlugIn = Rhino.PlugIns.PlugIn
def load():
    # Two copies would both answer to the same commands and blocks.
    if PlugIn.Find(System.Guid(u'$realId')) is not None:
        return u'the installed Curva Lite loaded in the test Rhino too.'
    if $(if ($Packaged) { 'True' } else { 'False' }):
        id = System.Guid(u'$testId')
        if PlugIn.Find(id) is None and not PlugIn.LoadPlugIn(id):
            return u'Rhino did not find the package.'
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
if ($Pictures) { New-Item -ItemType Directory -Force $Pictures | Out-Null }
$env:CURVALITE_TEST_PICTURES = $Pictures
$env:CURVALITE_TEST_SHOWN = if ($Shown) { '1' } else { '' }
$problem = $null
$output = @()
$rhino = $null
$userFolder = $env:USERPROFILE
try {
    $env:USERPROFILE = "$work\user"
    $rhino = Start-Process 'C:\Program Files\Rhino 8\System\Rhino.exe' -PassThru -WindowStyle Minimized -ArgumentList `
        '/nosplash', "/scheme=$scheme", "/runscript=`"_-RunPythonScript $short\load.py`""
    # Without this, PowerShell does not know the exit code afterwards.
    $null = $rhino.Handle
    $env:USERPROFILE = $userFolder
    $end = (Get-Date).AddMinutes($Minutes)
    $since = $null
    while (-not $rhino.WaitForExit(1000)) {
        Remove-Registration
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
    $env:USERPROFILE = $userFolder
    if ($rhino -and -not $rhino.HasExited) { Stop-Process -Id $rhino.Id -Force -Confirm:$false; $rhino.WaitForExit() }
    Remove-Item Env:CURVALITE_TEST_*
    # Remove only the link, and before the rest: deleting a folder can delete what a link in it points to.
    if (Test-Path $link) { [IO.Directory]::Delete($link) }
    # Programs that Rhino started can need a moment longer to let go of their files.
    for ($i = 0; (Test-Path $work) -and $i -lt 10; $i++) {
        if ($i) { Start-Sleep 1 }
        Remove-Item $work -Recurse -Force -ErrorAction Ignore
    }
    Remove-Item "$registry\Scheme: $scheme" -Recurse -Force -ErrorAction Ignore
    Remove-Registration
    $held | ForEach-Object { $_.ReleaseMutex() }
}
if ($problem) { "FAILED: $problem" }
if ($problem -or -not $output -or $output[-1] -ne 'Finished: 0') { exit 1 }