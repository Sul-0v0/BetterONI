param([string]$BaselineSrc)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work="$root\work\opt-logistics"
[void][IO.Directory]::CreateDirectory($work)
function Test-SensorCode([string]$src,[string]$name) {
    $src=(Resolve-Path -LiteralPath $src).Path
    $source=Get-Content -LiteralPath "$src\ColonyLogistics.cs" -Raw -Encoding UTF8
    $start=$source.IndexOf('        static int CountForSensor(')
    $stop=$source.IndexOf('        static void RedPort(',$start)
    $method=$source.Substring($start,$stop-$start)
    [IO.File]::WriteAllText("$work\$name.cs",
        'using System.Collections.Generic; namespace OxygenOptional { static partial class ColonyLogistics {'+$method+'} }')
    $exe="$work\$name.exe"
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:exe /optimize+ /codepage:65001 "/define:$name" "/out:$exe" "$src\ColonyLogisticsSpecies.cs" "$work\$name.cs" "$PSScriptRoot\LogisticsTests.cs"
    if($LASTEXITCODE){throw "$name compilation failed"}
    & $exe
    if($LASTEXITCODE){throw "$name sensor checks failed"}
}
if($BaselineSrc){Test-SensorCode $BaselineSrc 'BASELINE'}
Test-SensorCode "$root\src" 'CURRENT'
