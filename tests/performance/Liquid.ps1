#requires -Version 7.0
# Archives use a fixed regression checksum. If available, compare every frame
# directly with the 1.6.2 Git revision or a supplied pre-change source tree.
param([string]$Baseline)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$work=Join-Path $root 'work\opt163-liquid\tests'
[void][IO.Directory]::CreateDirectory($work)
$compare=[bool]$Baseline
if(!$compare -and (Test-Path -LiteralPath "$root/.git") -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $compare=[bool](& git -C $root rev-parse --verify --quiet "037e225^{commit}")
}
$options=if($compare){'/define:COMPARE'}else{'/define:ARCHIVE'}
$sources=foreach($file in 'Regions','Signals','Capture') {
    $name="src/Standalone/$file.cs"
    (Resolve-Path "$root/$name").Path
    if(!$compare){continue}
    if($Baseline) { $ref=[IO.File]::ReadAllText((Resolve-Path "$Baseline/$name").Path) }
    else {
        $ref=(& git -C $root show "037e225:$name") -join [Environment]::NewLine
        if($LASTEXITCODE){throw "Cannot read $name from 037e225"}
    }
    [IO.File]::WriteAllText("$work/$file.cs",$ref.Replace('namespace NewEffects {','namespace Reference {'))
    "$work\$file.cs"
}
$exe="$work\LiquidTests.exe"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /codepage:65001 /utf8output /optimize+ $options "/out:$exe" @sources "$PSScriptRoot\LiquidStubs.cs" "$PSScriptRoot\LiquidTests.cs"
if($LASTEXITCODE){throw 'Offline liquid test build failed'}
& $exe
if($LASTEXITCODE){throw 'Offline liquid test failed'}
