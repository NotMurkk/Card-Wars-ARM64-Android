# Run this from anywhere using PowerShell 7. Keep fixture types out of the Unity process.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$scripts = Join-Path $root 'Assets/Scripts/Assembly-CSharp'
Push-Location -LiteralPath $scripts
try {
    foreach ($script in 'Test-ChestLogic','Test-CoinCollection','Test-GiftLogic','Test-LeaderDrain','Test-ThorNavigation','Test-SwapBuilding','Test-SeasonalBindings') {
        pwsh -NoProfile -File (Join-Path $PSScriptRoot "$script.ps1")
        if ($LASTEXITCODE) { throw "$script failed" }
    }
    foreach ($script in 'collection-sort-check','collection-layout-check','box-guard-check','focus-restore-check') {
        pwsh -NoProfile -File (Join-Path $PSScriptRoot "$script.ps1") -Scripts $scripts
        if ($LASTEXITCODE) { throw "$script failed" }
    }
    python -B -m unittest discover -s $PSScriptRoot -p 'test_*.py' -v
    if ($LASTEXITCODE) { throw 'Python tests failed' }
} finally {
    Pop-Location
}
