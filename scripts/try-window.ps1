# Use the real windows of the app through UI Automation, as a user would.
# It deletes the settings, the record and the save of the app, so it needs -Force outside of CI.
param([Parameter(Mandatory)][string]$Exe, [string]$OutDir, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'try-window: this deletes your settings and your record; add -Force to run it' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace TryWindow -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
'@
$data = Join-Path $env:ProgramData 'Y.Y Magic\ReversiWpf'
$settings = Join-Path $data 'AppSetting.xml'
$save = Join-Path $data 'Save.xml'
$tree = [Windows.Automation.TreeScope]
$element = [Windows.Automation.AutomationElement]

function Assert($condition, [string]$message) {
  if (-not $condition) { throw "try-window: FAILED: $message" }
  Write-Host "ok: $message"
}
function Wait-For([scriptblock]$find, [string]$what, [int]$seconds = 20) {
  $deadline = (Get-Date).AddSeconds($seconds)
  while ((Get-Date) -lt $deadline) {
    $found = & $find
    if ($found) { return $found }
    Start-Sleep -Milliseconds 100
  }
  throw "try-window: waited too long for $what"
}
function Condition($property, $value) { [Windows.Automation.PropertyCondition]::new($property, $value) }
function Find($parent, [string]$id) {
  Wait-For { $parent.FindFirst($tree::Descendants, (Condition $element::AutomationIdProperty $id)) } $id
}
function Click($parent, [string]$id) {
  (Find $parent $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Choose($parent, [string]$id) {
  (Find $parent $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Open-Settings {
  Click $main 'btn_setting'
  $button = Find $main 'buttonCancel'
  [Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($button)
}
function Wait-Closed { [void](Wait-For { -not $main.FindFirst($tree::Descendants, (Condition $element::AutomationIdProperty 'buttonCancel')) } 'the settings to close') }
function Get-Images { $main.FindAll($tree::Descendants, (Condition $element::ControlTypeProperty ([Windows.Automation.ControlType]::Image))) }
# A square is a Canvas, which UI Automation cannot invoke, so use the mouse.
function Click-Square([int]$row, [int]$column, [int]$size) {
  # A click is ignored until the turn or the new game before it has ended.
  Start-Sleep -Milliseconds 500
  [void][TryWindow.Native]::SetForegroundWindow($process.MainWindowHandle)
  Click-Mouse (Get-Images)[$row * $size + $column]
}
function Click-Mouse($target) {
  $area = $target.Current.BoundingRectangle
  [void][TryWindow.Native]::SetCursorPos([int]($area.X + $area.Width / 2), [int]($area.Y + $area.Height / 2))
  Start-Sleep -Milliseconds 100
  [TryWindow.Native]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
  [TryWindow.Native]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
}
function Send-Keys([string]$keys) {
  [void][TryWindow.Native]::SetForegroundWindow($process.MainWindowHandle)
  Start-Sleep -Milliseconds 500
  [Windows.Forms.SendKeys]::SendWait($keys)
}
function Get-Moves { (Find $main 'textBoxMoves').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Wait-Moves([string]$moves, [bool]$canUndo) {
  [void](Wait-For { (Get-Moves) -eq $moves -and (Find $main 'btn_undo').Current.IsEnabled -eq $canUndo } "the moves '$moves' (now '$(Get-Moves)')")
  Assert $true "the moves are '$moves' and UNDO is $(if ($canUndo) { 'enabled' } else { 'disabled' })"
}
function Save-Picture([string]$name) {
  if (-not $OutDir) { return }
  New-Item $OutDir -ItemType Directory -Force | Out-Null
  $area = $main.Current.BoundingRectangle
  $bitmap = [Drawing.Bitmap]::new([int]$area.Width, [int]$area.Height)
  $graphics = [Drawing.Graphics]::FromImage($bitmap)
  $graphics.CopyFromScreen([int]$area.X, [int]$area.Y, 0, 0, $bitmap.Size)
  $bitmap.Save((Join-Path (Resolve-Path $OutDir) "$name.png"))
  $graphics.Dispose()
  $bitmap.Dispose()
}
function Count-Images { (Get-Images).Count }

function Start-App {
  $script:process = Start-Process (Resolve-Path $Exe) -PassThru
  $script:main = Wait-For {
    $process.Refresh()
    if ($process.HasExited) { throw 'try-window: the app ended' }
    if ($process.MainWindowHandle -ne 0) { $element::FromHandle($process.MainWindowHandle) }
  } 'the window'
  # The list of moves is empty at first, too, so wait for the number of stones, which comes after the board.
  [void](Wait-For { (Find $main 'label_sts2').Current.Name -match '^プレイヤー1 = \d' } 'the board')
}
function Stop-App {
  [void]$process.CloseMainWindow()
  Assert ($process.WaitForExit(10000)) 'the window closes'
}
function Wait-Title([string]$title) {
  [void](Wait-For { $main.Current.Name -eq $title } "the title '$title' (now '$($main.Current.Name)')")
  Assert $true "the title is '$title'"
}

Get-ChildItem $data -Filter *.xml -ErrorAction SilentlyContinue | Remove-Item
$updateOff = '<?xml version="1.0"?><ReversiUpdateState><mAuto>false</mAuto><mLastCheck>2027-01-01T00:00:00Z</mLastCheck></ReversiUpdateState>'
$updatePath = Join-Path $data 'Update.xml'
New-Item $data -ItemType Directory -Force | Out-Null # The app makes it at its first start.
Set-Content -Path $updatePath -Encoding UTF8 $updateOff
Start-App
try {
  # The first start uses the strong CPU.
  Wait-Title 'Reversi - 強い 0勝 0分 0敗'

  $window = Open-Settings
  Choose $window 'radioButtonMode2'
  Choose $window 'radioButtonMasuCntMenu3'
  Click $window 'buttonSave'
  Wait-Closed
  [void](Wait-For { (Get-Content $settings -Raw) -match '<mMasuCnt>10</mMasuCnt>' } 'the saved size')
  Assert ((Get-Content $settings -Raw) -match '<mMode>1</mMode>') 'the settings are saved'
  $saved = Get-Content $settings -Raw

  $window = Open-Settings
  Click $window 'buttonDefault'
  [void](Wait-For { (Find $window 'radioButtonMasuCntMenu2').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected } 'the default size')
  Click $window 'buttonCancel'
  Wait-Closed
  Start-Sleep -Seconds 1
  Assert ((Get-Content $settings -Raw) -eq $saved) 'cancel keeps the saved settings, even after the default button'

  foreach ($i in 1..3) { Click $main 'btn_reset'; Start-Sleep -Milliseconds 700 }
  $images = Count-Images
  Assert ($images -eq 100) "every square of the 10x10 board has one picture ($images pictures)"

  # Two players on the 10x10 board: black at g5, then white at g4.
  Wait-Moves '' $false
  Click-Square 4 6 10
  Wait-Moves '1g5' $true
  Click-Square 3 6 10
  Wait-Moves '1g5 2g4' $true
  Start-Sleep -Milliseconds 500
  Save-Picture 'moves'
  # Colors, speed and assist leave the game alone.
  $window = Open-Settings
  Choose $window 'radioButtonGameSpd1'
  Click $window 'buttonSave'
  Wait-Closed
  [void](Wait-For { (Get-Content $settings -Raw) -match '<mGameSpd>0</mGameSpd>' } 'the saved speed')
  Start-Sleep -Seconds 1
  Wait-Moves '1g5 2g4' $true
  Stop-App
  Start-App
  Wait-Moves '1g5 2g4' $true
  Click $main 'btn_undo'
  Wait-Moves '1g5' $true
  Click $main 'btn_undo'
  Wait-Moves '' $false
  Assert (-not (Test-Path $save)) 'there is no save without a move'

  # A broken save must not stop the app, and new rules start a new game.
  Stop-App
  Set-Content $save '<broken'
  Set-Content (Join-Path $data 'Record.xml') '<ReversiRecord><mWin><int>3</int></mWin></ReversiRecord>'
  Start-App
  Wait-Title 'Reversi'
  Wait-Moves '' $false
  Click-Square 4 6 10
  Wait-Moves '1g5' $true
  $window = Open-Settings
  Choose $window 'radioButtonMode1'
  Choose $window 'radioButtonType1'
  Click $window 'buttonSave'
  Wait-Closed
  Wait-Title 'Reversi - 弱い 3勝 0分 0敗'
  Wait-Moves '' $false
  Click-Square 4 6 10
  [void](Wait-For { (Get-Moves) -match '^1g5 2[a-j]([1-9]|10)$' } "the answer of the CPU (now '$(Get-Moves)')")
  Assert $true "the CPU answered: $(Get-Moves)"

  # The strong CPU and the dark theme, with the keyboard only. The first arrow shows the cursor in the middle, at f6.
  $window = Open-Settings
  Choose $window 'radioButtonType3'
  $theme = Find $window 'comboBoxTheme'
  $theme.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
  $item = Wait-For { $theme.FindFirst($tree::Descendants, (Condition $element::NameProperty 'ダーク')) } 'the dark theme'
  $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
  $theme.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
  Start-Sleep -Milliseconds 300
  Save-Picture 'setting'
  Click $window 'buttonSave'
  Wait-Closed
  # The app writes the file after the window has closed.
  [void](Wait-For { (Get-Content $settings -Raw) -match '<mTheme>1</mTheme>' } 'the saved theme')
  Assert $true 'the theme is saved'
  Wait-Title 'Reversi - 強い 0勝 0分 0敗'
  Wait-Moves '' $false
  Send-Keys '{UP}{UP}{RIGHT}'
  Start-Sleep -Milliseconds 300
  Save-Picture 'cursor'
  $watch = [Diagnostics.Stopwatch]::StartNew()
  Send-Keys '{ENTER}'
  [void](Wait-For { (Get-Moves) -match '^1g5 2[a-j]([1-9]|10)$' } "the answer of the strong CPU (now '$(Get-Moves)')")
  Assert $true "the strong CPU answered in $($watch.ElapsedMilliseconds) ms: $(Get-Moves)"
  Start-Sleep -Milliseconds 500
  Save-Picture 'dark'
  Send-Keys '^z'
  Wait-Moves '' $false
  Send-Keys ' ' # the cursor is still at g5
  [void](Wait-For { (Get-Moves) -match '^1g5 2' } 'the move with the space key')
  Send-Keys '{F2}'
  Wait-Moves '' $false
  # Escape hides the cursor, so the next arrow only shows it again, still at g5.
  # The arrows belong to the list of moves while it has the focus; Escape gives them back to the board.
  (Find $main 'textBoxMoves').SetFocus()
  Send-Keys '{ESC}{RIGHT}{ENTER}'
  [void](Wait-For { (Get-Moves) -match '^1g5 2' } 'the move after the cursor was hidden')
  Assert $true 'the cursor comes back where it was'
  $window = Open-Settings
  $updateCheck = Find $window 'checkBoxUpdate'
  Assert ($updateCheck.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'Off') 'startup update check begins off'
  $updateCheck.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
  Click $window 'buttonCancel'
  Wait-Closed
  Assert ((Get-Content $updatePath -Raw) -match '<mAuto>false</mAuto>') 'cancel leaves automatic update check off'
  $window = Open-Settings
  $updateCheck = Find $window 'checkBoxUpdate'
  $updateCheck.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
  Click $window 'buttonSave'
  Wait-Closed
  [void](Wait-For { (Get-Content $updatePath -Raw) -match '<mAuto>true</mAuto>' } 'the saved automatic update check')
  Assert ((Get-Content $updatePath -Raw) -match '<mAuto>true</mAuto>') 'save enables automatic update check'

  $window = Open-Settings
  Save-Picture 'update'
  Click $window 'buttonUpdate'
  $dialogCondition = Condition $element::ClassNameProperty '#32770'
  $dialog = Wait-For { $main.FindFirst($tree::Descendants, $dialogCondition) } 'the manual update dialog' 40
  Assert ($dialog.Current.Name -eq '更新') 'manual update dialog is named 更新'
  # The dialog can be found before its text is, so read it again until the text is there.
  $dialogText = ''
  for ($i = 0; $i -lt 50; $i++) {
    $dialogText = ($dialog.FindAll($tree::Descendants, [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' | '
    if ($dialogText -match '新しい版|最新の版|確認できませんでした') { break }
    Start-Sleep -Milliseconds 200
  }
  Save-Picture 'update-result'
  Assert ($dialogText -match '新しい版|最新の版|確認できませんでした') "update dialog reports: $dialogText"
  Write-Host "update result: $dialogText"
  # Some CI providers do not report this button as ControlType.Button.
  $noButton = Wait-For {
    $button = $dialog.FindFirst($tree::Descendants, (Condition $element::AutomationIdProperty '7'))
    if (-not $button) { $button = $dialog.FindFirst($tree::Descendants, (Condition $element::ClassNameProperty 'Button')) }
    $button
  } 'the update dialog close button'
  # The buttons of a message box do not support InvokePattern here, so use the mouse.
  if ($noButton) { Click-Mouse $noButton } else { throw 'try-window: update dialog has no close button' }
  [void](Wait-For { -not $main.FindFirst($tree::Descendants, $dialogCondition) } 'the manual update dialog to close')
  Assert (-not $process.HasExited) 'the app keeps running after update check'
  Click $window 'buttonCancel'
  Wait-Closed

  Set-Content -Path $updatePath -Encoding UTF8 $updateOff

  Stop-App
} finally {
  if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
  Get-ChildItem $data -Filter *.xml -ErrorAction SilentlyContinue | Remove-Item
}
Write-Output 'try-window: ok'
exit 0
