# Publish the self-contained Windows app as one executable.
param([string]$OutDir = 'artifacts/app', [string]$Version)
$ErrorActionPreference = 'Stop'
if ($PSBoundParameters.ContainsKey('Version') -and $Version -notmatch '^\d+\.\d+\.\d+$') { throw 'build-app: Version must be X.Y.Z.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$out = if ([IO.Path]::IsPathRooted($OutDir)) { [IO.Path]::GetFullPath($OutDir) } else { [IO.Path]::GetFullPath((Join-Path $root $OutDir)) }
$artifacts = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$insideArtifacts = $out.StartsWith($artifacts, [StringComparison]::OrdinalIgnoreCase)
if ($insideArtifacts) {
  if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
} elseif ((Test-Path -LiteralPath $out) -and @(Get-ChildItem -LiteralPath $out -Force).Count -gt 0) {
  throw 'build-app: OutDir must be empty or absent when it is outside the repository artifacts folder.'
}
New-Item -ItemType Directory -Path $out -Force | Out-Null
$project = Join-Path $root 'ReversiWpf/ReversiWpf.csproj'
$publish = @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', '-warnaserror', '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true', '-p:DebugType=none', '-p:SatelliteResourceLanguages=ja', '-o', $out)
if ($Version) { $publish += "-p:Version=$Version" }
& dotnet @publish
if ($LASTEXITCODE -ne 0) { throw "build-app: dotnet publish failed (exit $LASTEXITCODE)" }
$files = @(Get-ChildItem -LiteralPath $out -Force)
if ($files.Count -ne 1 -or $files[0].Name -ne 'ReversiWpf.exe' -or $files[0].PSIsContainer) { throw 'build-app: output must contain exactly ReversiWpf.exe.' }
if ($Version -and $files[0].VersionInfo.FileVersion -ne "$Version.0") { throw "build-app: executable FileVersion does not equal $Version.0." }
$files | Format-Table Name, Length
