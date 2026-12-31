#requires -Version 7.2
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path

# Keep the tested hot paths identical to the mod. Replace only game/Unity
# dependencies, installation and the source of the English name dictionary.
function Get-PanelSource([string]$file,[string]$start,[string]$end) {
    $source=[IO.File]::ReadAllText("$root/src/$file.cs").Replace("`r`n","`n").TrimEnd()
    $from=$source.IndexOf($start,[StringComparison]::Ordinal)
    if($from -lt 0){throw "Missing $start in $file"}
    $to=if($end){$source.IndexOf($end,$from,[StringComparison]::Ordinal)}else{$source.LastIndexOf('}')}
    if($to -le $from){throw "Missing end of $start in $file"}
    $source.Substring($from,$to-$from)
}
$checks=[IO.File]::ReadAllText("$PSScriptRoot/Panels.cs")
$sections=@{
    Models=@(
        Get-PanelSource ProductionMath 'internal static class ProductionMath'
        Get-PanelSource WeightReading 'internal struct WeightReading'
        Get-PanelSource OptionSearch 'internal static class OptionSearch' 'static readonly Dictionary<Option,SearchWords>'
        '}'
        Get-PanelSource OptionSearch 'internal sealed class SearchWords'
    )
    Search=@(
        Get-PanelSource SearchBuildings 'sealed class BuildingIndex' 'static readonly MethodInfo assign'
        Get-PanelSource SearchBuildings 'static void Extend' "    }`n}"
    )
    Food=Get-PanelSource PeopleQTables 'static bool AcceptFoodScroll' 'static void SizeTable'
    Inventory=@(
        Get-PanelSource ProductionInventory 'struct Count' 'static bool warned'
        Get-PanelSource ProductionInventory 'static Count Local' "    }`n}"
    )
    Station=Get-PanelSource StationRecipeView 'float Stock' 'static bool HasMetal'
}
foreach($section in $sections.Keys){$checks=$checks.Replace("// INSERT $section",($sections[$section] -join "`n"))}
Add-Type -TypeDefinition $checks
[PanelFixtures.Panels]::CheckSearch()
[PanelFixtures.Panels]::CheckScroll()
[PanelFixtures.Panels]::CheckStock()
[PanelFixtures.Panels]::CheckInventory()
