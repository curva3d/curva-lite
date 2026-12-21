# Builds the Rust core in release and the Rhino plug-in, with everything it needs beside it.
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release', [switch]$Tests)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
# Cargo and dotnet can be newer than this window. On GitHub they are only in the path that it has already.
$env:Path += ';' + [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

& "$PSScriptRoot\toolbar.ps1" | Out-Null

# The files that go out must not name the folders of whoever builds them.
$cargoHome = if ($env:CARGO_HOME) { $env:CARGO_HOME } else { "$env:USERPROFILE\.cargo" }
$env:CARGO_ENCODED_RUSTFLAGS = "--remap-path-prefix=$root=curva-lite", "--remap-path-prefix=$cargoHome=cargo" -join [char]0x1f

# Cargo writes its progress to stderr, which Windows PowerShell would treat as a failure.
$ErrorActionPreference = 'Continue'
cargo build --release --locked --quiet --manifest-path "$root\Cargo.toml" -p curvalite-ffi
if ($LASTEXITCODE) { throw 'The Rust core did not build.' }

$project = if ($Tests) { 'CurvaLite.Tests' } else { 'CurvaLite' }
& "$PSScriptRoot\mac-check.ps1"
dotnet build "$root\rhino\$project\$project.csproj" -c $Configuration -v quiet -nologo
if ($LASTEXITCODE) { throw 'The Rhino plug-in did not build.' }
"$root\rhino\CurvaLite\bin\$Configuration\net8.0"