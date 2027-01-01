#requires -Version 7.4
# Exercise the built installers without touching Harmony's process-wide patch table.
param([string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll")
$ErrorActionPreference='Stop'
$managed="$Game/OxygenNotIncluded_Data/Managed"
foreach($dll in '0Harmony','UnityEngine.CoreModule','Assembly-CSharp-firstpass','Assembly-CSharp'){
    [void][Reflection.Assembly]::LoadFrom("$managed/$dll.dll")
}
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$instance=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$options=$mod.GetType('OxygenOptional.Option',$true)
$settings=$mod.GetType('OxygenOptional.Settings',$true)
$s=[Activator]::CreateInstance($settings,$true)
$get=$settings.GetMethod('Get',$instance,$null,[type[]]@([string]),$null)
$set=$settings.GetMethod('Set',$instance,$null,[type[]]@([string],[int]),$null)
$defaults=foreach($o in $options.GetField('All',$static).GetValue($null)){
    if(!$options.GetField('IsToggle',$instance).GetValue($o)){continue}
    $key=$options.GetField('Key',$instance).GetValue($o)
    if($get.Invoke($s,@($key)) -eq 1){ $key }
}
if(($defaults | Sort-Object) -join ',' -ne 'CopyFacade,DragKeepVisible'){throw "Unexpected defaults: $defaults"}
foreach($key in $defaults){ $set.Invoke($s,@($key,0)) }
foreach($name in 'NaturalSeeds','NaturalTerrain'){
    $type=$mod.GetType("OxygenOptional.$name",$true)
    $arguments=if($name -eq 'NaturalSeeds'){, @($null,$false)}else{, @($null,$false,$false)}
    # A single unconditional call to harmony.Patch would throw here.
    $type.GetMethod('Install',$static).Invoke($null,$arguments)
    if(!$type.GetField('Registered',$static).GetValue($null)){throw "Lost saved prefab for $name"}
}
foreach($name in 'BuildQuality','DragAssist','SpringLimits'){
    $type=$mod.GetType("OxygenOptional.$name",$true)
    $type.GetMethod('Install',$static).Invoke($null,@($null,$s))
}
'PASS two defaults, disabled construction, selection and pressure installers need no Harmony instance'

# Check the local cleanup bindings against the actual game build.
$retired=$mod.GetType('OxygenOptional.RetiredBlueprint',$true)
foreach($field in 'markSpawned','cleared'){
    if(!$retired.GetField($field,$static).GetValue($null)){throw "Missing retired blueprint binding: $field"}
}
$spawn=[KMonoBehaviour].GetMethod('Spawn',$instance)
$calls=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($spawn).operand.Name
if($calls -notcontains 'get_isSpawned'){throw 'Review KMonoBehaviour.Spawn guard before shipping'}
$attach=$retired.GetMethod('Attach',$static)
$calls=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($attach).operand.Name
if($calls -notcontains 'add_instantiateFn' -or $calls -notcontains 'add_prefabSpawnFn' -or $calls -contains 'Patch'){
    throw 'Expected only local callbacks on retired blueprints'
}
'PASS saved-site bindings and prefab-local callbacks'
