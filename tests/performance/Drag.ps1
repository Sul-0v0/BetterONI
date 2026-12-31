#requires -Version 7.2
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
# Compile both production classes unchanged, in memory. Keep fake game types
# private to this fixture when other tests run in the same PowerShell process.
$units=foreach($file in "$root/src/DragEdgePan.cs","$root/src/DragPlacement.cs","$PSScriptRoot/Drag.cs") {
    "namespace DragFixtures {`n"+[IO.File]::ReadAllText($file)+"`n}"
}
Add-Type -TypeDefinition ($units -join "`n") -CompilerOptions '/optimize+'
[DragFixtures.Tests]::Run()
