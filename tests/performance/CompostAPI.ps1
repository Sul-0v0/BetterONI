# Optional integration check. Use the installed game's event entry directly.
param(
    [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot\..\..\package\OxygenOptional\OxygenOptional.dll"
)
$ErrorActionPreference='Stop'
$dir=Join-Path $Game 'OxygenNotIncluded_Data\Managed'
[void][Reflection.Assembly]::LoadFrom("$dir\0Harmony.dll")
$core=[Reflection.Assembly]::LoadFrom("$dir\Assembly-CSharp-firstpass.dll")
$gameLib=[Reflection.Assembly]::LoadFrom("$dir\Assembly-CSharp.dll")
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$eventType=$core.GetType('EventSystem+Entry',$true)
$constructor=$eventType.GetConstructor([type[]]@([int],[Action[object,object]],[object],[int]))
$owner=[object]::new()
$data=[object]::new()
$hits=[Collections.Generic.List[object]]::new()
$callback=[Action[object,object]]{param($receiver,$payload) $hits.Add($receiver); $hits.Add($payload)}
$entry=$constructor.Invoke(@(5,$callback,$owner,37))
$invoke=$eventType.GetMethod('Invoke')
$invoke.Invoke($entry,(,$data))
$invoke.Invoke($entry,[object[]]::new(1))
if($hits.Count -ne 4 -or ![object]::ReferenceEquals($hits[0],$owner) -or ![object]::ReferenceEquals($hits[1],$data) -or
   ![object]::ReferenceEquals($hits[2],$owner) -or $null -ne $hits[3]){throw 'Event context or dropped-item payload changed'}
$subscribe=$core.GetType('KMonoBehaviour',$true).GetMethod('Subscribe',[type[]]@([int],[Action[object,object]],[object]))
$item=$mod.GetType('OxygenOptional.SupplyCompostItem',$true)
$code=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($item.GetMethod('OnPrefabInit',[Reflection.BindingFlags]'NonPublic,Instance'))
$calls=0
for($i=2;$i -lt $code.Count;$i++){
    if($code[$i].operand -ne $subscribe){continue}
    if($code[$i-1].opcode -ne [Reflection.Emit.OpCodes]::Ldarg_0 -or
       $code[$i-2].opcode -ne [Reflection.Emit.OpCodes]::Ldsfld){throw 'Expected a shared handler and the current item'}
    ++$calls
}
if($calls -ne 2){throw "Expected two pre-spawn subscriptions, got $calls"}
$pickup=$gameLib.GetType('Pickupable',$true)
$id=$pickup.GetField('KPrefabID')
$element=$pickup.GetProperty('PrimaryElement').GetGetMethod()
$getter=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($element)
if($id.FieldType.Name -ne 'KPrefabID' -or $getter.Count -ne 3 -or
   $getter[1].operand.FieldType.Name -ne 'PrimaryElement'){throw 'Unexpected pickup component cache'}
'PASS native EventSystem.Entry dispatch, null release payload, two pre-spawn context subscriptions, pickup component fields'
