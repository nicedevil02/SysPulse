[CmdletBinding()]
param (
    [int]$ExplorerRestartCount = 20
)

Write-Host "=== SysPulse Chaos Testing Suite ===" -ForegroundColor Cyan

# 1. Explorer Restart Loop
Write-Host "`n[1/3] Testing Explorer Restart Resilience ($ExplorerRestartCount iterations)..." -ForegroundColor Yellow
for ($i = 1; $i -le $ExplorerRestartCount; $i++) {
    Write-Host "Restarting explorer.exe ($i / $ExplorerRestartCount)..."
    Stop-Process -Name "explorer" -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1500
    if (-not (Get-Process -Name "explorer" -ErrorAction SilentlyContinue)) {
        Start-Process "explorer.exe"
    }
    Start-Sleep -Seconds 2
}
Write-Host "Explorer restart test complete." -ForegroundColor Green

# 2. DPI Changes Simulation Notification
Write-Host "`n[2/3] Broadcast Display / Setting Change Notifications..." -ForegroundColor Yellow
[SysPulse.App.Native.Win32]::PostMessageW([IntPtr]0xFFFF, 0x007E /* WM_DISPLAYCHANGE */, 0, 0)
[SysPulse.App.Native.Win32]::PostMessageW([IntPtr]0xFFFF, 0x001A /* WM_SETTINGCHANGE */, 0, 0)

Write-Host "`nChaos testing cycle completed successfully." -ForegroundColor Green
