# Build the Windows installer with Inno Setup 6.
param(
  [Parameter(Mandatory)][string]$Version,
  [string]$OutDir = 'artifacts/installer',
  [string]$AppDir = 'artifacts/app',
  [ValidateSet('yes','no')][string]$CloseApps = 'yes'
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'build-installer: Version must be X.Y.Z.' }
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw "build-installer: Inno Setup 6 was not found: $compiler" }
$appRoot = if ([IO.Path]::IsPathRooted($AppDir)) { $AppDir } else { Join-Path $root $AppDir }
$app = Join-Path $appRoot 'ReversiWpf.exe'
if (-not (Test-Path -LiteralPath $app)) { throw "build-installer: app executable was not found: $app" }
$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item -ItemType Directory -Force $out | Out-Null
$iss = Join-Path $root 'installer/reversiwpf.iss'
& $compiler '/Qp' "/DAppVersion=$Version" "/DAppDir=$appRoot" "/DCloseApps=$CloseApps" "/O$out" $iss
if ($LASTEXITCODE -ne 0) { throw "build-installer: ISCC failed (exit $LASTEXITCODE)" }
$setup = Join-Path $out "ReversiWpf-Setup-$Version.exe"
if (-not (Test-Path -LiteralPath $setup)) { throw "build-installer: installer was not produced: $setup" }
$file = Get-Item -LiteralPath $setup
Write-Host "$($file.Name) $($file.Length)"
exit 0
