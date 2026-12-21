# Lists every library in the plug-in with its licence text, and stops when one does not fit GPL-3.0-or-later
# or has no text of its own. about.toml says which licences fit. Needs the internet.
param([string]$Output = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Output) { $Output = "$root\target\THIRD-PARTY-LICENCES.txt" }
$env:Path += ';' + [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
$targets = 'x86_64-pc-windows-msvc', 'aarch64-apple-darwin', 'x86_64-apple-darwin'
$aboutVersion = '0.9.3'
$line = '=' * 80

# Whether a licence expression can be met with the licences in about.toml. AND binds tighter than OR.
function Test-Licence([string]$expression, [string[]]$accepted) {
    # This exception only gives more permission. Old packages write "/" for OR.
    $rest = $expression.Replace(' WITH LLVM-exception', '').Replace('/', ' OR ')
    while ($rest -match '\(([^()]*)\)') {
        $inner = if (Test-Licence $Matches[1] $accepted) { $accepted[0] } else { 'none' }
        $rest = $rest.Replace($Matches[0], $inner)
    }
    foreach ($choice in $rest -split ' OR ') {
        $refused = @($choice -split ' AND ' | Where-Object { $accepted -notcontains $_.Trim() })
        if ($refused.Count -eq 0) { return $true }
    }
    return $false
}

# What cargo-about finds for the libraries that Cargo.lock names.
function Get-CargoLicence {
    $tools = "$root\target\tools"
    $about = "$tools\bin\cargo-about.exe"
    if (-not (Test-Path $about) -or (& $about --version) -ne "cargo-about $aboutVersion") {
        cargo install cargo-about --version $aboutVersion --locked --features cli --root $tools --force --quiet | Out-Host
        if ($LASTEXITCODE) { throw 'cargo-about could not be installed.' }
    }
    $json = "$root\target\licences.json"
    & $about generate --format json --locked --fail --manifest-path "$root\crates\curvalite-ffi\Cargo.toml" `
        --config "$root\about.toml" --output-file $json | Out-Host
    if ($LASTEXITCODE) { throw 'A licence is missing or does not fit GPL-3.0-or-later. See above.' }
    [IO.File]::ReadAllText($json) | ConvertFrom-Json
}

function ConvertFrom-Html([string]$html) {
    [Net.WebUtility]::HtmlDecode(($html -replace '<[^>]+>', ''))
}

# Rust's standard library is in the core too, but Cargo does not know that. The compiler comes with a page
# about it. That page also has the libraries of other systems and tools: only those that stand beside the
# compiled standard library for Windows or Mac count.
function Get-StandardLibrary([string[]]$accepted) {
    $sysroot = rustc --print sysroot
    $html = [IO.File]::ReadAllText("$sysroot\share\doc\rust\COPYRIGHT-library.html")
    $compiled = foreach ($target in $targets) {
        $files = Get-ChildItem "$sysroot\lib\rustlib\$target\lib\lib*.rlib" -ErrorAction Ignore
        if (-not $files) { throw "Rust has no $target yet. Run: rustup target add $target" }
        $files | ForEach-Object { $_.Name -replace '^lib(.+)-[0-9a-f]+\.rlib$', '$1' }
    }
    $start = $html.IndexOf('<h2 id="in-tree-files">')
    $end = $html.IndexOf('<h2 id="out-of-tree-dependencies">')
    if ($start -lt 0 -or $end -lt 0 -or -not $compiled) { throw 'The licence page of the Rust compiler has changed.' }
    $own = (ConvertFrom-Html $html.Substring($start, $end - $start)) -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ }
    foreach ($text in $own -match '^License: ') {
        if (-not (Test-Licence $text.Substring(9) $accepted)) { throw "The Rust standard library has a licence that does not fit: $text" }
    }
    $texts = foreach ($name in 'MIT', 'Apache-2.0', 'LLVM-exception', 'Unicode-3.0', 'BSD-2-Clause') {
        "--- $name ---`n`n" + [IO.File]::ReadAllText("$sysroot\share\doc\rust\licenses\$name.txt").Trim()
    }
    $libraries = foreach ($part in ($html.Substring($end) -split '<h3>' | Select-Object -Skip 1)) {
        $title = (ConvertFrom-Html $part.Substring(0, $part.IndexOf('</h3>'))) -replace '^[^A-Za-z0-9]+', ''
        $name, $version = $title -split '-(?=\d)', 2
        if ($compiled -notcontains $name.Replace('-', '_')) { continue }
        $licence = if ($part -match '<b>License:</b>([^<]*)') { $Matches[1].Trim() }
        if (-not $licence -or -not (Test-Licence $licence $accepted)) { throw "The licence of $title does not fit: '$licence'" }
        $notices = foreach ($notice in [regex]::Matches($part, '(?s)<summary>(.*?)</summary>\s*<pre>(.*?)</pre>')) {
            "--- $(ConvertFrom-Html $notice.Groups[1].Value) ---`n`n" + (ConvertFrom-Html $notice.Groups[2].Value).Trim()
        }
        if (-not $notices) { throw "The Rust compiler has no licence text for $title." }
        [pscustomobject]@{ Name = $name; Version = $version; Licence = $licence; Text = $notices -join "`n`n" }
    }
    [pscustomobject]@{ Version = (rustc --version); Own = ($own -join "`n") + "`n`n" + ($texts -join "`n`n"); Libraries = @($libraries) }
}

$accepted = [regex]::Matches(([regex]::Match([IO.File]::ReadAllText("$root\about.toml"), '(?s)accepted = \[(.*?)\]').Groups[1].Value), '"([^"]+)"') |
    ForEach-Object { $_.Groups[1].Value }
$found = Get-CargoLicence
$opoText = [IO.File]::ReadAllText("$root\opo\LICENSES\MIT.txt").Trim()
$packages = @{}
$texts = [ordered]@{}
foreach ($licence in $found.licenses) {
    foreach ($user in $licence.used_by) {
        $package = $user.crate
        if ($package.name -like 'curvalite-*') { continue }
        # An entry in about.toml would hide that a newer version has another licence.
        if (-not (Test-Licence $package.license $accepted)) { throw "The licence of $($package.name) does not fit: '$($package.license)'" }
        # The text in OPO's own repository has an empty line for the copyright holder.
        $text = if ($package.name -like 'opo-*' -and $licence.id -eq 'MIT') { $opoText } else { $licence.text.Trim() }
        if ($text -match '<year>|<copyright holders?>|<owner>') {
            throw "$($package.name) $($package.version) has no licence text of its own. Add it to about.toml."
        }
        $name = "$($package.name) $($package.version)"
        $packages[$name] = [pscustomobject]@{ Name = $package.name; Version = $package.version; Licence = $package.license }
        if (-not $texts.Contains($text)) { $texts[$text] = [pscustomobject]@{ Id = $licence.id; Users = @() } }
        $texts[$text].Users += $name
    }
}
$missing = @($found.crates | ForEach-Object { $_.package } | Where-Object { $_.name -notlike 'curvalite-*' -and -not $packages.ContainsKey("$($_.name) $($_.version)") })
if ($missing) { throw "No licence text for: $($missing.name -join ', ')" }
$standard = Get-StandardLibrary $accepted
# The list of steel sections is data, not a library. Its file says where it comes from; its licence text is kept beside it.
$steelText = [IO.File]::ReadAllText("$root\crates\curvalite-core\data\LICENSE-FreeCAD.txt").Trim()
$steelData = "Steel sections (crates/curvalite-core/data/steel_sections.csv): the families IPE, HEA, HEB, IS Angle, CHS and RHS from FreeCAD, file src/Mod/BIM/Presets/profiles.csv, commit 68f4a30a1b4be46176b883fcdab55a9de8c2433d, https://github.com/FreeCAD/FreeCAD.`nLicence: GNU Library General Public License 2.0 (the LICENSE file of that commit; its source files say LGPL-2.1-or-later). Section 3 of that licence lets the user apply the ordinary GPL, version 2 or any newer one, so the file is used with Curva Lite under GPL-3.0-or-later.`n`n$steelText"

$format = '{0,-28} {1,-12} {2}'
$parts = @(
    "Curva Lite contains the libraries below. Curva Lite itself is licensed under GPL-3.0-or-later: see`nLICENSE.txt and RHINO-EXCEPTION.md. The objects in the opo folder have their own licences beside them."
    "Where a library gives a choice of licences, the text below is of the one that Curva Lite uses."
    "$line`nRUST LIBRARIES IN THE CORE (curvalite.dll, libcurvalite.dylib)`nSome are only in the one for Windows or the one for Mac. A few of these only work while it is built, such as serde_derive and syn.`n$line"
    (($packages.Values | Sort-Object Name, Version | ForEach-Object { $format -f $_.Name, $_.Version, $_.Licence }) -join "`n")
    "$line`nRUST STANDARD LIBRARY IN THE CORE`n$($standard.Version)`n$line"
    (@($format -f 'std, core, alloc', '', 'MIT OR Apache-2.0, with the parts named further below') + @($standard.Libraries | ForEach-Object { $format -f $_.Name, $_.Version, $_.Licence }) -join "`n")
    "$line`n.NET LIBRARIES`n$line"
    'None. Curva Lite uses RhinoCommon and Eto, which are part of Rhino and are not in this package.'
    "$line`nDATA IN THE CORE`n$line"
    $steelData
)
foreach ($text in $texts.Keys) { $parts += "$line`n$($texts[$text].Id)`nUsed by: $($texts[$text].Users -join ', ')`n$line"; $parts += $text }
$parts += "$line`nRust standard library`n$line", $standard.Own
foreach ($library in $standard.Libraries) { $parts += "$line`nRust standard library: $($library.Name) $($library.Version)`n$line", $library.Text }
New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
[IO.File]::WriteAllText($Output, (($parts -join "`n`n").Replace("`r`n", "`n") + "`n"), (New-Object Text.UTF8Encoding $true))
"$($packages.Count) libraries and $($standard.Libraries.Count) of the Rust standard library: every licence fits GPL-3.0-or-later."
$Output
