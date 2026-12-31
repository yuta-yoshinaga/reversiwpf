# Build the app for distribution with the MSBuild of Visual Studio, and copy the files to ship.
# scripts/lint.sh compiles the same sources in another project, only as a check.
param([string]$OutDir = 'artifacts/app', [string]$Version = "")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$assemblyInfo = Join-Path $root 'ReversiWpf/Properties/AssemblyInfo.cs'
$originalBytes = $null
if ($Version) {
  if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "build-app: invalid version: $Version" }
  $originalBytes = [IO.File]::ReadAllBytes($assemblyInfo)
  try {
    $hasBom = $originalBytes.Length -ge 3 -and $originalBytes[0] -eq 0xEF -and $originalBytes[1] -eq 0xBB -and $originalBytes[2] -eq 0xBF
    $offset = if ($hasBom) { 3 } else { 0 }
    $source = [Text.Encoding]::UTF8.GetString($originalBytes, $offset, $originalBytes.Length - $offset)
    $pattern = '(?m)^\[assembly: AssemblyFileVersion\("1\.0\.0\.0"\)\]'
    $found = [regex]::Matches($source, $pattern)
    if ($found.Count -ne 1) { throw "build-app: expected exactly one AssemblyFileVersion line, found $($found.Count)" }
    $source = [regex]::Replace($source, $pattern, ('[assembly: AssemblyFileVersion("' + $Version + '.0")]'))
    $encoded = [Text.Encoding]::UTF8.GetBytes($source)
    if ($hasBom) { $replacement = [byte[]](@(0xEF, 0xBB, 0xBF) + $encoded) } else { $replacement = $encoded }
    [IO.File]::WriteAllBytes($assemblyInfo, $replacement)
  } catch {
    [IO.File]::WriteAllBytes($assemblyInfo, $originalBytes)
    throw
  }
}
try {
  $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
  $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
  if (-not $msbuild) { throw 'build-app: MSBuild of Visual Studio was not found' }

  $bin = Join-Path $root 'ReversiWpf/bin/Release'
  if (Test-Path -LiteralPath $bin) { Remove-Item -LiteralPath $bin -Recurse -Force }
  & dotnet restore (Join-Path $root 'tools/WpfBuildCheck/WpfBuildCheck.csproj')
  if ($LASTEXITCODE -ne 0) { throw "build-app: dotnet restore failed (exit $LASTEXITCODE)" }
  $referenceRoot = Join-Path $env:USERPROFILE '.nuget\packages\microsoft.netframework.referenceassemblies.net461'
  $versions = @(Get-ChildItem -LiteralPath $referenceRoot -Directory)
  if ($versions.Count -ne 1) { throw "build-app: expected exactly one net461 reference assemblies version, found $($versions.Count)." }
  $referenceBuild = Join-Path $versions[0].FullName 'build'
  if (-not (Test-Path -LiteralPath $referenceBuild)) { throw "build-app: reference assemblies build directory not found: $referenceBuild" }
  & $msbuild (Join-Path $root 'ReversiWpf/ReversiWpf.csproj') '-t:Rebuild' '-nologo' '-v:minimal' '-warnaserror' `
    '-p:Configuration=Release' "-p:TargetFrameworkRootPath=$referenceBuild"
  if ($LASTEXITCODE -ne 0) { throw "build-app: MSBuild failed (exit $LASTEXITCODE)" }
  if (-not (Test-Path -LiteralPath $bin)) { throw "build-app: build output directory not found: $bin" }
  $dlls = @(Get-ChildItem -LiteralPath $bin -Filter *.dll -Recurse)
  if ($dlls.Count) { throw "build-app: the app must not need a DLL: $($dlls.Name -join ', ')" }
  $exe = Join-Path $bin 'ReversiWpf.exe'
  $config = Join-Path $bin 'ReversiWpf.exe.config'
  if (-not (Test-Path -LiteralPath $exe)) { throw 'build-app: the app executable was not produced.' }
  if (-not (Test-Path -LiteralPath $config)) { throw 'build-app: the app config was not produced.' }
  $out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
  New-Item -Path $out -ItemType Directory -Force | Out-Null
  Copy-Item $exe, $config -Destination $out
  $files = @(Get-ChildItem -LiteralPath $out -File)
  if ($files.Count -ne 2 -or @($files.Name | Where-Object { $_ -notin @('ReversiWpf.exe', 'ReversiWpf.exe.config') }).Count -ne 0) { throw 'build-app: output must contain only the app executable and config.' }
  $files | Format-Table Name, Length
  if ($Version) {
    $builtExe = Join-Path $out 'ReversiWpf.exe'
    $fileVersion = (Get-Item -LiteralPath $builtExe).VersionInfo.FileVersion
    if ($fileVersion -ne "$Version.0") { throw "build-app: expected file version $Version.0, found $fileVersion" }
  }
} finally {
  if ($null -ne $originalBytes) { [IO.File]::WriteAllBytes($assemblyInfo, $originalBytes) }
}
exit 0
