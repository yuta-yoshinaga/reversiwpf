# Install, update, start and uninstall the app. Only for CI: it changes the Windows of the current user.
param(
  [Parameter(Mandatory)][string]$Previous,
  [Parameter(Mandatory)][string]$PreviousVersion,
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$LogDir
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'test-installer: run this only in CI' }
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $env:LOCALAPPDATA 'Programs\ReversiWpf'
$exe = Join-Path $app 'ReversiWpf.exe'
$settings = Join-Path $env:ProgramData 'Y.Y Magic\ReversiWpf\AppSetting.xml'
$shortcuts = @('Programs', 'Desktop' | ForEach-Object { Join-Path ([Environment]::GetFolderPath($_)) 'ReversiWpf.lnk' })
$sources = @{
  'ReversiWpf.exe'        = Join-Path $root 'artifacts/app/ReversiWpf.exe'
  'ReversiWpf.exe.config' = Join-Path $root 'artifacts/app/ReversiWpf.exe.config'
  'LICENSE'               = Join-Path $root 'LICENSE'
}
New-Item -ItemType Directory -Force $LogDir | Out-Null

function Assert($condition, $message) {
  if (-not $condition) { throw "test-installer: FAILED: $message" }
  Write-Host "ok: $message"
}
function Entries {
  @('HKCU:\Software', 'HKLM:\Software', 'HKLM:\Software\WOW6432Node' | ForEach-Object {
    Get-ItemProperty "$_\Microsoft\Windows\CurrentVersion\Uninstall\*" -ErrorAction SilentlyContinue
  } | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -like '*ReversiWpf*' })
}
function Run($file, $log, [switch]$MustFail) {
  $process = Start-Process (Resolve-Path $file) -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$LogDir\$log`""
  if (-not $process.WaitForExit(120000)) { $process.Kill(); throw "test-installer: FAILED: $log did not end in 2 minutes" }
  Assert (($process.ExitCode -ne 0) -eq [bool]$MustFail) "$log exit code is $($process.ExitCode)"
}
function AssertInstalled($expected) {
  $names = @(Get-ChildItem $app -Recurse -File -Force | Where-Object Name -NotLike 'unins*' | ForEach-Object Name | Sort-Object)
  Assert (($names -join ' ') -eq (@($sources.Keys | Sort-Object) -join ' ')) "only the files of the app are installed ($names)"
  foreach ($name in $sources.Keys) {
    Assert ((Get-FileHash (Join-Path $app $name)).Hash -eq (Get-FileHash $sources[$name]).Hash) "$name equals the build"
  }
  $entries = @(Entries)
  Assert ($entries.Count -eq 1) "there is one entry in the list of apps ($($entries.Count))"
  Assert ($entries[0].DisplayName -eq 'ReversiWpf' -and $entries[0].DisplayVersion -eq $expected) "the entry shows ReversiWpf $expected"
  Assert ($entries[0].PSPath -like '*HKEY_CURRENT_USER*') 'the entry belongs to the user, so no administrator is needed'
  foreach ($shortcut in $shortcuts) {
    Assert (Test-Path $shortcut) "$shortcut exists"
    Assert ((New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath -eq $exe) "$shortcut starts the app"
  }
}

Assert (-not (Test-Path $app) -and -not (Entries)) 'nothing is installed yet'
Assert ((Get-Item $sources['ReversiWpf.exe']).VersionInfo.FileVersion -eq "$Version.0") "the app has version $Version"
Assert ((Get-Item $Installer).VersionInfo.FileVersion.Trim() -in $Version, "$Version.0") "the installer has version $Version"

Run $Previous 'install.log'
AssertInstalled $PreviousVersion
# Both installers hold the same files, so break the installed ones to see that the update replaces them.
Set-Content $exe 'old'
Set-Content "$exe.config" 'old'
Run $Installer 'update.log'
AssertInstalled $Version

& (Join-Path $PSScriptRoot 'smoke-app.ps1') $exe
Assert (Test-Path $settings) 'the app saved its settings'

$game = Start-Process $exe -PassThru
foreach ($i in 1..60) {
  $game.Refresh()
  if ($game.HasExited -or $game.MainWindowTitle -match '^Reversi( - |$)') { break }
  Start-Sleep -Milliseconds 500
}
Assert (-not $game.HasExited -and $game.MainWindowTitle -match '^Reversi( - |$)') 'the installed app is open'
Run "$app\unins000.exe" 'uninstall-while-open.log' -MustFail
Start-Sleep -Seconds 2
AssertInstalled $Version
$game.Refresh()
Assert (-not $game.HasExited) 'the open game goes on'
[void]$game.CloseMainWindow()
Assert ($game.WaitForExit(10000)) 'the app ends when its window closes'

# Hold the file for a moment, as Windows can do after the app has ended: the uninstaller must wait.
$lock = [IO.File]::Open($exe, 'Open', 'Read', 'Read')
$release = Start-ThreadJob { Start-Sleep -Milliseconds 1500; ($using:lock).Dispose() }
Run "$app\unins000.exe" 'uninstall.log'
$release | Receive-Job -Wait -AutoRemoveJob
# The uninstaller goes on in a copy of itself for a moment.
foreach ($i in 1..60) {
  $left = @(@($app) + $shortcuts | Where-Object { Test-Path $_ }) + @(Entries | ForEach-Object PSPath)
  if (-not $left) { break }
  Start-Sleep -Milliseconds 500
}
Assert (-not $left) "the uninstaller removes everything ($left)"
Assert (Test-Path $settings) 'the settings stay'
Write-Output 'test-installer: ok'
exit 0
