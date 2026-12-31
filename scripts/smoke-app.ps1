# Start the app, wait for its main window, and close it. A crash shows another title or none.
param([Parameter(Mandatory)][string]$Exe, [string]$Title = 'Reversi', [int]$TimeoutSeconds = 30, [string]$Screenshot)
$ErrorActionPreference = 'Stop'
if ($env:CI) {
  $data = Join-Path $env:ProgramData 'Y.Y Magic\ReversiWpf'
  $update = Join-Path $data 'Update.xml'
  if (-not (Test-Path $update)) {
    New-Item -ItemType Directory -Force $data | Out-Null
    Set-Content -Path $update -Encoding UTF8 '<?xml version="1.0"?><ReversiUpdateState><mAuto>false</mAuto><mLastCheck>2027-01-01T00:00:00Z</mLastCheck></ReversiUpdateState>'
  }
}
# The record of the games may follow the name.
$pattern = "^$([regex]::Escape($Title))( - |$)"
$stdout = [System.IO.Path]::GetTempFileName()
$process = $null
try {
  $process = Start-Process (Resolve-Path $Exe) -PassThru -RedirectStandardOutput $stdout
  $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
  do {
    Start-Sleep -Milliseconds 500
    $process.Refresh()
    if ($process.HasExited) { throw "smoke-app: the process ended at once (exit $($process.ExitCode))" }
  } until ($process.MainWindowTitle -match $pattern -or (Get-Date) -gt $deadline)
  # An error dialog may follow the first window.
  Start-Sleep -Seconds 3
  $process.Refresh()
  if ($process.HasExited) { throw "smoke-app: the process ended after its window opened (exit $($process.ExitCode))" }
  if ($process.MainWindowTitle -notmatch $pattern) { throw "smoke-app: the window title is '$($process.MainWindowTitle)', not '$Title'" }
  if (-not $process.Responding) { throw 'smoke-app: the window does not respond' }
  Add-Type -AssemblyName System.Drawing, System.Windows.Forms
  if (-not ('Smoke.Native' -as [type])) {
    Add-Type -Namespace Smoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, int[] rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
'@
  }
  $rect = [int[]]::new(4)
  if (-not [Smoke.Native]::GetWindowRect($process.MainWindowHandle, $rect)) { throw 'smoke-app: cannot read the window size' }
  if ($Screenshot) {
    # PrintWindow also draws the part of the window that does not fit on the screen.
    New-Item (Split-Path $Screenshot) -ItemType Directory -Force | Out-Null
    $bitmap = [System.Drawing.Bitmap]::new($rect[2] - $rect[0], $rect[3] - $rect[1])
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    $drawn = [Smoke.Native]::PrintWindow($process.MainWindowHandle, $dc, 2)
    $graphics.ReleaseHdc($dc)
    if (-not $drawn) { throw 'smoke-app: cannot draw the window' }
    $bitmap.Save((Join-Path (Resolve-Path (Split-Path $Screenshot)) (Split-Path $Screenshot -Leaf)))
    $graphics.Dispose()
    $bitmap.Dispose()
  }
  # The buttons are at the bottom of the window, so a window that is too tall hides them.
  $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
  Write-Output "smoke-app: window top $($rect[1]) bottom $($rect[3]), work area top $($area.Top) bottom $($area.Bottom)"
  if ($rect[1] -lt $area.Top -or $rect[3] -gt $area.Bottom) { throw 'smoke-app: the window does not fit on the screen' }
  [void]$process.CloseMainWindow()
  if (-not $process.WaitForExit(10000)) { throw 'smoke-app: the window did not close' }
  Get-Content $stdout | ForEach-Object { "app: $_" }
  # LoadSettingXml is expected on a first launch with no settings file; only window or save exceptions fail.
  $startupErrors = @(Get-Content $stdout | Where-Object { $_ -match '^(MainWindow\(|SaveSettingXml\(|SaveXmlFile\(|SaveGame\()' })
  if ($startupErrors.Count -gt 0) { throw "smoke-app: startup exception: $($startupErrors -join [Environment]::NewLine)" }
  Write-Output "smoke-app: ok (window '$($process.MainWindowTitle)')"
} finally {
  if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id -Force }
  Remove-Item $stdout -Force -ErrorAction SilentlyContinue
}
exit 0
