# Exercise the actual game's two list reads without launching or patching ONI.
param(
    [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot\..\..\package\OxygenOptional\OxygenOptional.dll"
)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'OxygenNotIncluded_Data\Managed'
[void][Reflection.Assembly]::LoadFrom("$managed\0Harmony.dll")
$gameAssembly=[Reflection.Assembly]::LoadFrom("$managed\Assembly-CSharp.dll")
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$type=$mod.GetType('OxygenOptional.ColonyLogistics',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$find=$type.GetMethod('FindCounts',$flags)
$edit=$type.GetMethod('FilterCounts',$flags)
$method=$gameAssembly.GetType('LogicCritterCountSensor').GetMethod('Sim200ms')
$code=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
$sites=$find.Invoke($null,(,$code))
if($sites.Count -ne 2 -or $sites[0] -le $sites[1]){throw 'Stock creature or egg read not found'}
$label=[HarmonyLib.PatchProcessor]::CreateILGenerator($method).DefineLabel()
$code[$sites[0]].labels.Add($label)
$output=$edit.Invoke($null,(,$code))
if($output.Count -ne $code.Count+2){throw 'Unexpected edit count'}
$n=0
for($i=0;$i -lt $code.Count;$i++){
    if($i -in $sites) {
        if($output[$n].opcode -ne [Reflection.Emit.OpCodes]::Ldarg_0 -or
           $output[$n].labels.Count -ne $code[$i].labels.Count -or
           $output[$n+1].labels.Count -or $output[$n+1].operand.Name -ne 'CountForSensor' -or
           $code[$i].operand.Name -ne 'get_Count'){throw "Invalid count edit at $i"}
        $n++
    }elseif(![object]::ReferenceEquals($code[$i],$output[$n])){throw "Unexpected mutation at $i"}
    $n++
}
if(!$code[$sites[0]].labels.Contains($label)){throw 'Changed original branch target'}
foreach($site in $sites){
    $partial=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($code)
    $partial.RemoveAt($site)
    if($null -ne $find.Invoke($null,(,$partial))){throw 'Partially modified count logic accepted'}
    $duplicate=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($code)
    $duplicate.AddRange($code.GetRange($site-1,2))
    if($null -ne $find.Invoke($null,(,$duplicate))){throw 'Ambiguous count logic accepted'}
}
if($null -ne $find.Invoke($null,(,$output))){throw 'Double patch accepted'}
'PASS game Sim200ms, exact two edits, labels and original IL preserved, missing and duplicate reads rejected'
