param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\EngineSimulator",
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue)
if ($dotnet) { $dotnet = $dotnet.Source } else { $dotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe" }
Push-Location $root
try {
    & $dotnet build -c Release -p:GameDir="$GameDir"
    if ($LASTEXITCODE -ne 0) { throw "build failed" }

    $stage = Join-Path $root "dist\package-$Version"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage | Out-Null

    Copy-Item "dist\CombustorChallenges.dll" $stage
    Copy-Item "INSTALL.txt" $stage
    if (Test-Path "..\docs\MOD.md") {
        Copy-Item "..\docs\MOD.md" (Join-Path $stage "README.md")
    }

    $zip = Join-Path $root "dist\CombustorChallenges_v$Version.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
    Write-Host "Packaged $zip"
}
finally {
    Pop-Location
}
