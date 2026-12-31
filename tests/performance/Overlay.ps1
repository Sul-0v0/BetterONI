#requires -Version 7.4
# For the same measurements on 503bbf2, rerun in a fresh pwsh with
# -BaselineSource pointing to that revision's unmodified src directory.
param([string]$BaselineSource)
$ErrorActionPreference='Stop'
$src=if ($BaselineSource) { $BaselineSource } else { "$PSScriptRoot/../../src" }
$flags=@('/optimize+')
if ($BaselineSource) { $flags+='/define:BASELINE' }
$files=@("$PSScriptRoot/Overlay.cs")
foreach($suffix in '','Outlets','Outline','Pressure') {
    $files+=(Resolve-Path -LiteralPath "$src/ColonyOverlays$suffix.cs").Path
}
Add-Type -Path $files -CompilerOptions $flags
[OverlayTests]::Run()
