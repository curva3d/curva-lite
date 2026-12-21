# Makes a package for Rhino's Package Manager in dist\. Nothing is published: to install it, add the dist
# folder as a source in Rhino's options, or run Yak.exe install with --source.
param(
    # Another folder than dist, for a package that is only tested.
    [string]$To = '',
    # libcurvalite.dylib, which tools/mac-core.sh makes on a Mac. With it, the package is for Windows and Mac.
    [string]$MacCore = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$yak = 'C:\Program Files\Rhino 8\System\Yak.exe'
$built = & "$PSScriptRoot\build.ps1" -Configuration Release | Select-Object -Last 1
$version = ([xml](Get-Content "$root\rhino\Directory.Build.props")).Project.PropertyGroup.Version

$dist = if ($To) { $To } else { "$root\dist" }
$stage = "$dist\files"
# Packages of other versions stay: they may be installed somewhere.
$system = if ($MacCore) { 'any' } else { 'win' }
$package = "$dist\curvalite-$version-rh8-$system.yak"
foreach ($old in $stage, $package) { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item "$built\CurvaLite.rhp", "$built\CurvaLite.rui", "$built\CurvaLite.deps.json", "$built\curvalite.dll" $stage
if ($MacCore) {
    # A file for both processors starts with these bytes, and then says that there are two parts.
    $start = [BitConverter]::ToString([IO.File]::ReadAllBytes((Resolve-Path $MacCore)), 0, 8)
    if ($start -ne 'CA-FE-BA-BE-00-00-00-02') { throw "$MacCore is not a core for both kinds of Mac." }
    Copy-Item $MacCore "$stage\libcurvalite.dylib"
}
Copy-Item "$root\opo" $stage -Recurse
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
Copy-Item "$root\RHINO-EXCEPTION.md" $stage
Copy-Item "$root\rhino\CurvaLite\icon.png" $stage
& "$PSScriptRoot\licences.ps1" "$stage\THIRD-PARTY-LICENCES.txt" | Out-Host
# The licence list says that no other library is in the package.
$extra = Get-ChildItem $stage -Recurse -Include *.dll, *.exe, *.rhp, *.dylib | Where-Object Name -notin 'CurvaLite.rhp', 'curvalite.dll', 'libcurvalite.dylib'
if ($extra) { throw "Not in the licence list: $($extra.Name -join ', ')" }
[IO.File]::WriteAllText("$stage\manifest.yml", @"
name: curvalite
version: $version
authors:
- Curva Lite contributors
description: Architecture tools for Rhino. This early version draws walls, curtain walls, slabs, doors, windows, columns, beams, stairs, railings and spaces, with tags, guides, tables, plans and sections.
url: https://github.com/curva3d/curva-lite
icon: icon.png
keywords:
- architecture
- wall
- door
- opening
- level
"@)

if (Test-Path $yak) {
    Push-Location $stage
    try {
        $ErrorActionPreference = 'Continue'
        # Without a platform, the package is for both.
        if ($MacCore) { & $yak build } else { & $yak build --platform win }
        if ($LASTEXITCODE) { throw 'Yak could not make the package.' }
    }
    finally { Pop-Location }
    # Yak names the package after the RhinoCommon it was built with. It is meant for every Rhino 8.
    $made = Get-ChildItem "$stage\*.yak"
    Move-Item $made.FullName $package
}
else {
    # GitHub has no Rhino, so no Yak either. A package is a ZIP file with manifest.yml at the top:
    # https://developer.rhino3d.com/guides/yak/the-anatomy-of-a-package/
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $from = (Resolve-Path $stage).Path
    $zip = [IO.Compression.ZipFile]::Open($package, 'Create')
    try {
        foreach ($file in Get-ChildItem $from -Recurse -File) {
            # A Mac does not see \ as the sign between folders.
            $name = $file.FullName.Substring($from.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $name)
        }
    }
    finally { $zip.Dispose() }
}
Get-Item $package | ForEach-Object { '{0} ({1:0.0} MB)' -f $_.FullName, ($_.Length / 1MB) }