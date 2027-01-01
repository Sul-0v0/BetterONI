#requires -Version 7.4
param(
    [string]$Game = 'E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Cecil
)
$ErrorActionPreference = 'Stop'
$gameDir = (Resolve-Path -LiteralPath $Game).Path
$managed = Join-Path $gameDir 'OxygenNotIncluded_Data/Managed'
if (!(Test-Path -LiteralPath "$managed/Assembly-CSharp.dll")) {
    throw '请用 -Game 指定含 OxygenNotIncluded_Data 的游戏安装目录。'
}

Push-Location -LiteralPath $PSScriptRoot
try {
    & ./build.ps1 -Game $gameDir
    # Use a separate process for each test to keep game assembly loads independent.
    foreach ($suite in 'SettingsTests','InteractionTests','NavigationTests','SearchTests','MiningTests','menu17/Check',
                        'terrainArt/Check','radiation17/Check','translation17/Check','terrain17/Check','exuberant/Check',
                        'menu17/ToggleRows','optin/Rules','optin/Blueprints','dig-both/Check') {
        $params = @('-NoProfile','-File',"./tests/$suite.ps1")
        if ($suite -in 'SettingsTests','InteractionTests','MiningTests','radiation17/Check','translation17/Check','terrain17/Check','optin/Blueprints','dig-both/Check') {
            $params += @('-Game',$gameDir)
        }
        & pwsh @params
        if ($LASTEXITCODE) { throw "$suite failed" }
    }
    if ($Cecil) {
        & pwsh -NoProfile -File ./tests/planting/Check.ps1 -Cecil $Cecil
        if ($LASTEXITCODE) { throw 'Planting checks failed' }
    }
    & ./package.ps1
} finally {
    Pop-Location
}
