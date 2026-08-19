[CmdletBinding()]
param (
    [int]$DurationHours = 72,
    [int]$IntervalMinutes = 5,
    [string]$ProcessName = "SysPulse"
)

$logFile = "$PSScriptRoot\soak_results.csv"
"Timestamp,PrivateWorkingSetMB,GdiHandles,UserHandles,ThreadCount" | Set-Content $logFile

$endTime = (Get-Date).AddHours($DurationHours)
Write-Host "Starting soak monitor for '$ProcessName' until $endTime (sample every ${IntervalMinutes}m)..." -ForegroundColor Cyan

while ((Get-Date) -lt $endTime) {
    $proc = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($proc) {
        $pwsMb = [Math]::Round($proc.PrivateMemorySize64 / (1024 * 1024), 2)
        $threads = $proc.Threads.Count
        $handle = $proc.Handle
        
        # Get GUI handles via user32
        $gdi = [SysPulse.App.Native.Win32]::GetGuiResources($handle, 0)
        $user = [SysPulse.App.Native.Win32]::GetGuiResources($handle, 1)

        $line = "$((Get-Date).ToString('o')),$pwsMb,$gdi,$user,$threads"
        Add-Content -Path $logFile -Value $line
        Write-Host $line
    } else {
        Write-Warning "Process '$ProcessName' is not running."
    }
    Start-Sleep -Seconds ($IntervalMinutes * 60)
}
