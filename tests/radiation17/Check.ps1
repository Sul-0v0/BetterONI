#requires -Version 7.4
param(
    [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot\..\..\package\OxygenOptional\OxygenOptional.dll"
)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'OxygenNotIncluded_Data\Managed'
[void][Reflection.Assembly]::LoadFrom("$managed\0Harmony.dll")
[void][Reflection.Assembly]::LoadFrom("$managed\Assembly-CSharp-firstpass.dll")
$gameLib=[Reflection.Assembly]::LoadFrom("$managed\Assembly-CSharp.dll")
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$type=$mod.GetType('OxygenOptional.RadiationReaction',$true)
$target=$type.GetMethod('FindComparison',$flags).Invoke($null,$null)
if(!$target){throw 'No radiation reaction callback'}
$edit=$type.GetMethod('RaiseThreshold',$flags)
$configured=$type.GetField('configured',$flags)
$monitor=$gameLib.GetType('RadiationMonitor',$true)
$checker=$monitor.GetMethod('CheckRadiationLevel',$flags)
$caller=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($checker)
$loads=@($caller | Where-Object {$_.operand -eq $monitor.GetField('COMPARE_REACT')})
if($loads.Count -ne 1){throw 'Exposure reaction no longer uses one comparison'}
$emotes=@($caller | Where-Object {$_.operand.Name -in 'Radiation_Glare','Radiation_Itch'})
if($emotes.Count -ne 2 -or $emotes[0].operand.Name -ne 'Radiation_Glare' -or
    $caller.IndexOf($loads[0]) -ge $caller.IndexOf($emotes[0])){throw 'Exposure and sickness emote layout changed'}
$code=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($target)
$smiType=$monitor.GetNestedType('Instance')
$smi=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($smiType)
function Test-RadiationPredicate($body,[int]$threshold){
    # Emit the game's comparison only. No patching, game simulation or Unity calls.
    $dynamic=[Reflection.Emit.DynamicMethod]::new('ExposureTest',[bool],[type[]]@([object],$smiType,[single]))
    $il=$dynamic.GetILGenerator()
    foreach($op in $body){
        if($null -eq $op.operand){ $il.Emit($op.opcode) }
        elseif($op.operand -is [single]){ $il.Emit($op.opcode,[single]$op.operand) }
        elseif($op.operand -is [Reflection.FieldInfo]){ $il.Emit($op.opcode,[Reflection.FieldInfo]$op.operand) }
        else {throw 'Unexpected comparison operand'}
    }
    foreach($factor in [single[]]@(.33,.66,1,2,100)){
        $smi.difficultySettingMod=$factor
        $boundary=[single]($threshold*$factor)
        foreach($rate in [single[]]@(0,132,133,$boundary,($boundary-.01),($boundary+.01),200000,[single]::NaN)){
            $actual=$dynamic.Invoke($null,@($null,$smi,$rate))
            if($actual -ne ($rate -ge $boundary)){throw "Wrong decision at $rate vs $boundary"}
        }
    }
}
Test-RadiationPredicate $code 133
foreach($setting in 134,480,1200){
    $configured.SetValue($null,$setting)
    $edited=$edit.Invoke($null,(,$code))
    if($edited.Count -ne $code.Count -or $code[1].operand -ne 133 -or $edited[1].operand -ne $setting){
        throw 'Threshold edit changed the original instructions'
    }
    for($i=0;$i -lt $code.Count;$i++){
        if($i -ne 1 -and ![object]::ReferenceEquals($edited[$i],$code[$i])){throw "Unexpected instruction edit $i"}
    }
    Test-RadiationPredicate $edited $setting
}
'PASS stock and three custom thresholds at all five difficulty factors, inclusive boundary, original instructions preserved'
function Assert-RadiationUnchanged($inputCode){
    $out=$edit.Invoke($null,(,$inputCode))
    if($out.Count -ne $inputCode.Count){throw 'Unexpected comparison length change'}
    for($i=0;$i -lt $out.Count;$i++){
        if(![object]::ReferenceEquals($out[$i],$inputCode[$i])){throw "Modified foreign or disabled code at $i"}
    }
}
foreach($setting in 0,132,133,1201){
    $configured.SetValue($null,$setting)
    Assert-RadiationUnchanged $code
}
$configured.SetValue($null,480)
$other=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($code)
$other[1]=[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldc_R4,[single]310)
Assert-RadiationUnchanged $other
if($other[1].operand -ne 310){throw 'Overwrote a foreign threshold'}
$other[1]=$code[1]
$other.Insert(0,[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop))
Assert-RadiationUnchanged $other
$other.RemoveAt(0)
$other[5]=[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Cgt)
Assert-RadiationUnchanged $other
'PASS disabled, stock, out-of-range, changed threshold, extra instructions and changed comparison'
