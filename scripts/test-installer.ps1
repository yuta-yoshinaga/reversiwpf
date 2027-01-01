# Install, update, start and uninstall the app. Only for CI: it changes the Windows of the current user.
param(
  [Parameter(Mandatory)][string]$Released,
  [Parameter(Mandatory)][string]$Previous,
  [Parameter(Mandatory)][string]$PreviousVersion,
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$Next,
  [Parameter(Mandatory)][string]$NextVersion,
  [Parameter(Mandatory)][string]$NextApp,
  [Parameter(Mandatory)][string]$LogDir
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'test-installer: run this only in CI' }
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $env:LOCALAPPDATA 'Programs\ReversiWpf'
$exe = Join-Path $app 'ReversiWpf.exe'
$settings = Join-Path $env:ProgramData 'Y.Y Magic\ReversiWpf\AppSetting.xml'
$data = Split-Path $settings
$save = Join-Path $data 'Save.xml'
$shortcuts = @('Programs', 'Desktop' | ForEach-Object { Join-Path ([Environment]::GetFolderPath($_)) 'ReversiWpf.lnk' })
$sources = @{
  'ReversiWpf.exe'        = Join-Path $root 'artifacts/app/ReversiWpf.exe'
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
# A program of the CI machine sometimes holds the new exe. The installer would close it, and then the whole machine stops responding.
# So the installer must not close any program here.
function Run($file, $log, [switch]$MustFail) {
  $process = Start-Process (Resolve-Path $file) -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS', "/LOG=`"$LogDir\$log`""
  if (-not $process.WaitForExit(120000)) { $process.Kill(); throw "test-installer: FAILED: $log did not end in 2 minutes" }
  Assert (($process.ExitCode -ne 0) -eq [bool]$MustFail) "$log exit code is $($process.ExitCode)"
}
function Wait-Title($game, $title) {
  $deadline = (Get-Date).AddSeconds(60)
  while ((Get-Date) -lt $deadline) {
    $game.Refresh()
    if ($game.HasExited) { throw 'test-installer: the app exited before opening' }
    if ($game.MainWindowTitle -match $title) { return }
    Start-Sleep -Milliseconds 500
  }
  throw "test-installer: the app did not open with title $title"
}
function Wait-Uninstalled($description) {
  foreach ($i in 1..60) {
    $left = @(@($app) + $shortcuts | Where-Object { Test-Path $_ }) + @(Entries | ForEach-Object PSPath)
    if (-not $left) { break }
    Start-Sleep -Milliseconds 500
  }
  Assert (-not $left) "$description removes everything ($left)"
}
function AssertInstalled($expected, $expectedExe = $sources['ReversiWpf.exe']) {
  $names = @(Get-ChildItem $app -Recurse -File -Force | Where-Object Name -NotLike 'unins*' | ForEach-Object Name | Sort-Object)
  Assert (($names -join ' ') -eq (@($sources.Keys | Sort-Object) -join ' ')) "only the files of the app are installed ($names)"
  foreach ($name in $sources.Keys) {
    $expectedPath = if ($name -eq 'ReversiWpf.exe') { $expectedExe } else { $sources[$name] }
    Assert ((Get-FileHash (Join-Path $app $name)).Hash -eq (Get-FileHash $expectedPath).Hash) "$name equals the build"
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

# 1.3.0 is the last version on .NET Framework, so its files differ from the ones of this build.
function AssertReleased {
  Assert ((Get-Item $exe).VersionInfo.FileVersion.Trim() -eq '1.3.0.0') 'the released executable has version 1.3.0.0'
  Assert (Test-Path "$exe.config") 'the released install has its exe.config'
  $entries = @(Entries)
  Assert ($entries.Count -eq 1 -and $entries[0].DisplayVersion -eq '1.3.0') 'the released install has one 1.3.0 list entry'
}

Assert (-not (Test-Path $app) -and -not (Entries)) 'nothing is installed yet'
Assert ((Test-Path $Released) -and (Get-Item $Released).VersionInfo.FileVersion.Trim() -in '1.3.0', '1.3.0.0') 'the released 1.3.0 installer is available'
Run $Released 'released-1.3.0-install.log'
AssertReleased
New-Item -ItemType Directory -Force $data | Out-Null
$settingXml = '<?xml version="1.0"?><ReversiSetting><mMode>0</mMode><mType>0</mType><mMasuCntMenu>3</mMasuCntMenu><mMasuCnt>10</mMasuCnt><mGameSpd>0</mGameSpd></ReversiSetting>'
$recordXml = '<?xml version="1.0"?><ReversiRecord><mWin><int>4</int><int>0</int><int>0</int><int>0</int></mWin><mDraw><int>0</int><int>0</int><int>0</int><int>0</int></mDraw><mLose><int>1</int><int>0</int><int>0</int><int>0</int></mLose></ReversiRecord>'
Set-Content -Path $settings -Encoding UTF8 $settingXml
Set-Content -Path (Join-Path $data 'Record.xml') -Encoding UTF8 $recordXml
Set-Content -Path (Join-Path $data 'Update.xml') -Encoding UTF8 '<?xml version="1.0"?><ReversiUpdateState><mAuto>false</mAuto></ReversiUpdateState>'
$releasedGame = Start-Process $exe -PassThru
Wait-Title $releasedGame 'Reversi - 弱い 4勝 0分 1敗'
Assert ($releasedGame.MainWindowTitle -eq 'Reversi - 弱い 4勝 0分 1敗') 'released 1.3.0 reads the record and opens with the expected title'
[void]$releasedGame.CloseMainWindow()
Assert ($releasedGame.WaitForExit(10000)) 'released 1.3.0 closes after writing settings'
Assert ((Get-Content $settings -Raw) -match '<mMasuCnt>10</mMasuCnt>') 'released 1.3.0 reads and writes the nondefault settings'
Run $Installer 'update-released-1.3.0.log'
Assert (-not (Test-Path "$exe.config")) 'upgrading removes the obsolete exe.config'
AssertInstalled $Version
$newVersionGame = Start-Process $exe -PassThru
Wait-Title $newVersionGame 'Reversi - 弱い 4勝 0分 1敗'
Assert ($newVersionGame.MainWindowTitle -eq 'Reversi - 弱い 4勝 0分 1敗') 'new app keeps the record in its window title'
[void]$newVersionGame.CloseMainWindow()
Assert ($newVersionGame.WaitForExit(10000)) 'new app closes after settings migration'
Run "$app\unins000.exe" 'upgrade-uninstall.log'
Wait-Uninstalled 'the upgrade check uninstalls before the baseline checks'
Get-ChildItem $data -Filter *.xml -ErrorAction SilentlyContinue | Remove-Item -Force

Assert ((Get-Item $sources['ReversiWpf.exe']).VersionInfo.FileVersion -eq "$Version.0") "the app has version $Version"
Assert ((Get-Item $Installer).VersionInfo.FileVersion.Trim() -in $Version, "$Version.0") "the installer has version $Version"

Run $Previous 'install.log'
AssertInstalled $PreviousVersion
# Both installers hold the same files, so break the installed ones to see that the update replaces them.
Set-Content $exe 'old'
Set-Content "$exe.config" 'old'
Run $Installer 'update.log'
Assert (-not (Test-Path "$exe.config")) 'the obsolete exe.config is removed by the update'
AssertInstalled $Version

& (Join-Path $PSScriptRoot 'smoke-app.ps1') $exe
Assert (Test-Path $settings) 'the app saved its settings'
dotnet run --project (Join-Path $root 'tools/UpdateTest') -c Release -- $exe $Next $NextVersion
Assert ($LASTEXITCODE -eq 0) 'the installed app updates itself in the Windows UI test'
AssertInstalled $NextVersion $NextApp
Run "$app\unins000.exe" 'self-update-uninstall.log'
Wait-Uninstalled 'the self-update test uninstalls the updated installation'
Get-ChildItem $data -Filter *.xml -ErrorAction SilentlyContinue | Remove-Item -Force

# An in-app update waits for the old process, then starts the newly installed app with its saved game.
function UpdateWhileOpen($oldInstaller, $oldVersion, $label) {
  Run $oldInstaller "$label-install.log"
  if ($oldVersion -eq '1.3.0') { AssertReleased } else { AssertInstalled $oldVersion }
  New-Item -ItemType Directory -Force $data | Out-Null
  Set-Content -Path $settings -Encoding UTF8 '<?xml version="1.0"?><ReversiSetting><mMode>0</mMode><mType>0</mType><mMasuCntMenu>3</mMasuCntMenu><mMasuCnt>10</mMasuCnt><mGameSpd>0</mGameSpd></ReversiSetting>'
  Set-Content -Path (Join-Path $data 'Record.xml') -Encoding UTF8 $recordXml
  Set-Content -Path (Join-Path $data 'Update.xml') -Encoding UTF8 '<?xml version="1.0"?><ReversiUpdateState><mAuto>false</mAuto></ReversiUpdateState>'
  Set-Content -Path $save -Encoding UTF8 '<?xml version="1.0"?><ReversiSave><mMode>0</mMode><mType>0</mType><mPlayer>1</mPlayer><mMasuCnt>10</mMasuCnt><mUndone>0</mUndone><mMoves>1g5 2g4</mMoves></ReversiSave>'
  $oldGame = Start-Process $exe -PassThru
  Wait-Title $oldGame '^Reversi( - |$)'
  $updateLog = Join-Path $LogDir "$label-update-while-open.log"
  $updateArgs = @('/SILENT', '/NORESTART', '/NORESTARTAPPLICATIONS', '/NOCLOSEAPPLICATIONS', '/UPDATE=1', ('/LOG="' + $updateLog + '"'))
  $updater = Start-Process (Resolve-Path $Installer) -PassThru -ArgumentList $updateArgs
  Start-Sleep -Seconds 2
  $updater.Refresh()
  Assert (-not $updater.HasExited) "$label update waits while the old app is open"
  Assert ((Entries)[0].DisplayVersion -eq $oldVersion) "$oldVersion stays registered while the app is open"
  [void]$oldGame.CloseMainWindow()
  Assert ($oldGame.WaitForExit(10000)) "$oldVersion app closes for the update"
  Assert ($updater.WaitForExit(120000) -and $updater.ExitCode -eq 0) "$label update installer exits successfully"
  AssertInstalled $Version
  Assert (-not (Test-Path "$exe.config")) "$label update removes the obsolete exe.config"
  $updatedGame = $null
  $launchDeadline = (Get-Date).AddSeconds(60)
  while ((Get-Date) -lt $launchDeadline -and -not $updatedGame) {
    $updatedGame = Get-Process ReversiWpf -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.Path -eq $exe } | Select-Object -First 1
    if (-not $updatedGame) { Start-Sleep -Milliseconds 500 }
  }
  Assert ($updatedGame -and $updatedGame.MainWindowTitle -match '^Reversi') "$label updated app reopens automatically"
  Start-Sleep -Seconds 3
  Assert ((Get-Content $save -Raw) -match '1g5 2g4') "$label saved game continues after updating"
  Assert ((Get-Content $settings -Raw) -match '<mMasuCnt>10</mMasuCnt>') "$label update preserves the nondefault board size"
  Assert ((Get-Content (Join-Path $data 'Record.xml') -Raw) -match '<int>4</int>') "$label update preserves the wins"
  Assert ((Get-Content (Join-Path $data 'Record.xml') -Raw) -match '<int>1</int>') "$label update preserves the loss"
  Assert ($updatedGame.MainWindowTitle -eq 'Reversi - 弱い 4勝 0分 1敗') "$label update keeps the record title"
  [void]$updatedGame.CloseMainWindow()
  Assert ($updatedGame.WaitForExit(10000)) "$label updated app closes"
  Remove-Item $save -Force -ErrorAction SilentlyContinue
}

UpdateWhileOpen $Previous $PreviousVersion 'previous'
Run "$app\unins000.exe" 'previous-open-uninstall.log'
Wait-Uninstalled 'the first open-update scenario uninstalls before the released scenario'
Get-ChildItem $data -Filter *.xml -ErrorAction SilentlyContinue | Remove-Item -Force
UpdateWhileOpen $Released '1.3.0' 'released-1.3.0'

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
Wait-Uninstalled 'the uninstaller'
Assert (Test-Path $settings) 'the settings stay'
Write-Output 'test-installer: ok'
exit 0
