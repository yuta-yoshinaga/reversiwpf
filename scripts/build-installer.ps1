# Compile the per-user Windows installer from the app files in artifacts/app.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "build-installer: invalid version: $Version" }
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'artifacts/app'
foreach ($file in @('ReversiWpf.exe', 'ReversiWpf.exe.config')) {
  if (-not (Test-Path -LiteralPath (Join-Path $app $file) -PathType Leaf)) { throw "build-installer: app file not found: $file" }
}
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
if (-not (Test-Path -LiteralPath $iscc -PathType Leaf)) { throw "build-installer: Inno Setup compiler not found: $iscc" }
$iss = Join-Path $root 'installer/reversiwpf.iss'
& $iscc "/DAppVersion=$Version" $iss
if ($LASTEXITCODE -ne 0) { throw "build-installer: ISCC failed (exit $LASTEXITCODE)" }
$output = Join-Path $root "artifacts/installer/ReversiWpf-Setup-$Version.exe"
if (-not (Test-Path -LiteralPath $output -PathType Leaf)) { throw "build-installer: installer was not produced: $output" }
exit 0
