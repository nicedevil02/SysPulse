[CmdletBinding()]
param (
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$rootDir = Resolve-Path "$PSScriptRoot\.."
$dotnetExe = if (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { "$env:USERPROFILE\.dotnet\dotnet.exe" } else { "dotnet" }

Write-Host "=== SysPulse Build Pipeline ===" -ForegroundColor Cyan
Write-Host "Root: $rootDir"
Write-Host "Dotnet: $dotnetExe"

# 1. Clean & Restore
Write-Host "`n[1/5] Restoring packages..." -ForegroundColor Yellow
& $dotnetExe restore "$rootDir\SysPulse.sln"

# 2. Build
Write-Host "`n[2/5] Building solution ($Configuration)..." -ForegroundColor Yellow
& $dotnetExe build "$rootDir\SysPulse.sln" -c $Configuration --no-restore

# 3. Test
Write-Host "`n[3/5] Running unit tests..." -ForegroundColor Yellow
& $dotnetExe test "$rootDir\tests\SysPulse.Core.Tests\SysPulse.Core.Tests.csproj" -c $Configuration --no-build

# 4. Publish x64
$distDir = "$rootDir\dist"
if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

Write-Host "`n[4/5] Publishing win-x64 NativeAOT..." -ForegroundColor Yellow
try {
    & $dotnetExe publish "$rootDir\src\SysPulse.App\SysPulse.App.csproj" -c $Configuration -r win-x64 --self-contained -p:PublishAot=true -o "$distDir\x64"
    Copy-Item "$distDir\x64\SysPulse.App.exe" "$distDir\SysPulse-x64.exe" -Force
} catch {
    Write-Warning "NativeAOT build failed, falling back to SingleFile + Trimmed..."
    & $dotnetExe publish "$rootDir\src\SysPulse.App\SysPulse.App.csproj" -c $Configuration -r win-x64 --self-contained -p:PublishAot=false -p:PublishSingleFile=true -p:PublishTrimmed=true -o "$distDir\x64"
    Copy-Item "$distDir\x64\SysPulse.App.exe" "$distDir\SysPulse-x64.exe" -Force
}

# 5. Checksums
Write-Host "`n[5/5] Generating SHA-256 Checksums..." -ForegroundColor Yellow
$files = Get-ChildItem "$distDir\SysPulse-*.exe"
$checksums = foreach ($file in $files) {
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash
    "$hash  $($file.Name)"
}
$checksums | Set-Content "$distDir\SHA256SUMS.txt"
$checksums | ForEach-Object { Write-Host $_ -ForegroundColor Green }

Write-Host "`nBuild succeeded! Artifacts ready in: $distDir" -ForegroundColor Green
