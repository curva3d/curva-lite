# Stops when the plug-in calls a library of Windows without saying so. The compiler cannot know what is in such a
# library. With the mark SupportedOSPlatform("windows") it can, and then it wants another way for Mac (CA1416).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$wrong = foreach ($file in Get-ChildItem "$root/rhino/CurvaLite" -Recurse -Filter *.cs | Where-Object FullName -notmatch '[\\/](obj|bin)[\\/]') {
    $number = 0
    foreach ($line in [IO.File]::ReadAllLines($file.FullName)) {
        $number++
        if ($line -notmatch '\b(DllImport|LibraryImport)(Attribute)?\(') { continue }
        # NativeCore.cs calls our own core, which is there for both.
        $isCore = $file.Name -eq 'NativeCore.cs' -and $line -match '\(Library,'
        if (-not $isCore -and $line -notmatch 'SupportedOSPlatform\("(windows|macos)"\)') { "$($file.Name), line ${number}: $($line.Trim())" }
    }
}
if ($wrong) {
    throw "These calls work on one system only. Write [DllImport(...), SupportedOSPlatform(`"windows`")] and give Mac its own way:`n$($wrong -join "`n")"
}
