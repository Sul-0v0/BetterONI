#requires -Version 7.2
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
# Keep the production counter intact. Compile the test grid in its own namespace
# so other offline fixtures can coexist in a single PowerShell process.
$units=foreach($file in "$root/src/DragRoomCount.cs","$PSScriptRoot/DragRooms.cs") {
    "namespace DragRoomFixtures {`n"+[IO.File]::ReadAllText($file)+"`n}"
}
Add-Type -TypeDefinition ($units -join "`n") -CompilerOptions '/optimize+'
[DragRoomFixtures.Tests]::Run()
