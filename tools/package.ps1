# Makes a package for Rhino's Package Manager in dist\. Nothing is published: to install it, add the dist
# folder as a source in Rhino's options, or run Yak.exe install with --source.
param(
    # Another folder than dist, for a package that is only tested.
    [string]$To = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$yak = 'C:\Program Files\Rhino 8\System\Yak.exe'
$built = & "$PSScriptRoot\build.ps1" -Configuration Release | Select-Object -Last 1
$version = ([xml](Get-Content "$root\rhino\Directory.Build.props")).Project.PropertyGroup.Version

$dist = if ($To) { $To } else { "$root\dist" }
$stage = "$dist\files"
# Packages of other versions stay: they may be installed somewhere.
$package = "$dist\curvalite-$version-rh8-win.yak"
foreach ($old in $stage, $package) { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item "$built\CurvaLite.rhp", "$built\CurvaLite.rui", "$built\CurvaLite.deps.json", "$built\curvalite.dll" $stage
Copy-Item "$root\opo" $stage -Recurse
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
Copy-Item "$root\RHINO-EXCEPTION.md" $stage
Copy-Item "$root\rhino\CurvaLite\icon.png" $stage
& "$PSScriptRoot\licences.ps1" "$stage\THIRD-PARTY-LICENCES.txt" | Out-Host
# The licence list says that no other library is in the package.
$extra = Get-ChildItem $stage -Recurse -Include *.dll, *.exe, *.rhp | Where-Object Name -notin 'CurvaLite.rhp', 'curvalite.dll'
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

Push-Location $stage
try {
    $ErrorActionPreference = 'Continue'
    & $yak build --platform win
    if ($LASTEXITCODE) { throw 'Yak could not make the package.' }
}
finally { Pop-Location }
# Yak names the package after the RhinoCommon it was built with. It is meant for every Rhino 8.
$made = Get-ChildItem "$stage\*.yak"
Move-Item $made.FullName $package
Get-Item $package | ForEach-Object { '{0} ({1:0.0} MB)' -f $_.FullName, ($_.Length / 1MB) }