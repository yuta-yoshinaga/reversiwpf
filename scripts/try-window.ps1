# Use the real windows of the app through UI Automation, as a user would.
# It deletes the saved settings of the app, so it needs -Force outside of CI.
param([Parameter(Mandatory)][string]$Exe, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'try-window: this deletes your settings; add -Force to run it' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$settings = Join-Path $env:ProgramData 'Y.Y Magic\ReversiWpf\AppSetting.xml'
$tree = [Windows.Automation.TreeScope]
$element = [Windows.Automation.AutomationElement]

function Assert($condition, [string]$message) {
  if (-not $condition) { throw "try-window: FAILED: $message" }
  Write-Host "ok: $message"
}
function Wait-For([scriptblock]$find, [string]$what) {
  $deadline = (Get-Date).AddSeconds(20)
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
function Count-Images { $main.FindAll($tree::Descendants, (Condition $element::ControlTypeProperty ([Windows.Automation.ControlType]::Image))).Count }

if (Test-Path $settings) { Remove-Item $settings }
$process = Start-Process (Resolve-Path $Exe) -PassThru
try {
  $main = Wait-For {
    $process.Refresh()
    if ($process.HasExited) { throw 'try-window: the app ended' }
    if ($process.MainWindowHandle -ne 0) { $element::FromHandle($process.MainWindowHandle) }
  } 'the window'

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

  [void]$process.CloseMainWindow()
  Assert ($process.WaitForExit(10000)) 'the window closes'
} finally {
  if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
  if (Test-Path $settings) { Remove-Item $settings }
}
Write-Output 'try-window: ok'
exit 0
