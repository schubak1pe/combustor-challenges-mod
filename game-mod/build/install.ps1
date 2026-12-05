param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\EngineSimulator",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dll = Join-Path $root "dist\CombustorChallenges.dll"

if (-not (Test-Path $dll)) {
    throw "Build the mod first: dotnet build -c Release -p:GameDir=`"$GameDir`""
}

$process = Get-Process -Name "EngineSimulator" -ErrorAction SilentlyContinue
if ($process -and -not $Force) {
    throw "Combustor is running. Close it (or pass -Force) before copying the DLL."
}

$mods = Join-Path $GameDir "Mods"
if (-not (Test-Path $mods)) {
    throw "Mods folder not found: $mods"
}

Copy-Item -Path $dll -Destination (Join-Path $mods "CombustorChallenges.dll") -Force
Write-Host "Installed to $mods\CombustorChallenges.dll"
Write-Host "Start the game and check MelonLoader\Latest.log for '[Challenges] ready'."
