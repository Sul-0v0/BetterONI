#requires -Version 7.0
# Pass a pre-change source tree to run outside a Git checkout.
param([string]$Baseline)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $root 'work\perf-next\liquid'
[void][IO.Directory]::CreateDirectory($work)
$sources=foreach($file in 'Regions','Signals','Capture') {
    $name="src/Standalone/$file.cs"
    if($Baseline) { $ref=[IO.File]::ReadAllText((Resolve-Path "$Baseline/$name").Path) }
    else {
        $ref=(& git -C $root show "ff7edde:$name") -join [Environment]::NewLine
        if($LASTEXITCODE){throw 'Supply the unmodified 1.5.1 source tree with -Baseline.'}
    }
    [IO.File]::WriteAllText("$work/$file.cs",$ref.Replace('namespace NewEffects {','namespace Reference {'))
    (Resolve-Path "$root/$name").Path
    "$work\$file.cs"
}
$exe="$work\LiquidTests.exe"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /codepage:65001 /utf8output /optimize+ "/out:$exe" @sources "$PSScriptRoot\LiquidStubs.cs" "$PSScriptRoot\LiquidTests.cs"
if($LASTEXITCODE){throw 'Offline liquid test build failed'}
& $exe
if($LASTEXITCODE){throw 'Offline liquid test failed'}
