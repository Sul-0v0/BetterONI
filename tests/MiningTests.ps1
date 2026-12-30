#requires -Version 7.0
param(
    [string]$Game = 'E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly = "$PSScriptRoot\..\package\OxygenOptional\OxygenOptional.dll",
    [string]$Managed = (Join-Path $Game 'OxygenNotIncluded_Data\Managed')
)
$ErrorActionPreference = 'Stop'
$Managed = (Resolve-Path -LiteralPath $Managed).Path
if (!(Test-Path -LiteralPath $Assembly -PathType Leaf)) { throw 'Build the mod first with build.ps1 or specify -Assembly' }
[void][Reflection.Assembly]::LoadFrom("$Managed\0Harmony.dll")
$gameAssembly = [Reflection.Assembly]::LoadFrom("$Managed\Assembly-CSharp.dll")
# Avoid locking the built mod while editing and repeating the tests.
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$type = $mod.GetType('OxygenOptional.Mining', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$finder = $type.GetMethod('FindYield', $flags)
$change = $type.GetMethod('ChangeYield', $flags)
$method = $gameAssembly.GetType('WorldDamage').GetMethod('OnDigComplete',[Type[]]@([int],[single],[single],[uint16],[byte],[int]))
if ($method.GetParameters()[1].Name -ne 'mass') { throw 'mass argument changed' }
$code = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
function Assert-YieldIndex ($list, $index, $name) {
    $actual = $finder.Invoke($null, (, $list))
    if ($actual -ne $index) { throw "$name got $actual expected $index" }
    "PASS $name"
}
$index = $finder.Invoke($null, (, $code))
if ($index -lt 1 -or $code[$index].operand -ne 0.5) { throw 'Vanilla dig result not uniquely located' }
"PASS game method matched at instruction $index"
$type.GetField('yieldFraction', $flags).SetValue($null,[single]4)
$out = $change.Invoke($null, (, $code))
if ($out.Count -ne $code.Count -or $out[$index].operand -ne 4 -or $code[$index].operand -ne 0.5) { throw 'operand mismatch' }
for ($n = 0; $n -lt $code.Count; ++$n) {
    if ($n -ne $index -and ![object]::ReferenceEquals($out[$n], $code[$n])) { throw "Unexpected change $n" }
}
'PASS exactly one literal replaced, original chain preserved'
Assert-YieldIndex $out -1 'another yield already active'
$dup = [Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($code)
$dup.AddRange($code)
Assert-YieldIndex $dup -1 'ambiguous targets'
$code[$index + 17].operand = $null
Assert-YieldIndex $code -1 'missing SpawnResource'
$code = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
$code.Insert(0, [HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldc_R4, [single]0.5))
$code.Insert(1, [HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Pop))
Assert-YieldIndex $code ($index + 2) 'unrelated 0.5 preceding original code'
$code[$index + 12].opcode = [Reflection.Emit.OpCodes]::Ldloc_1
Assert-YieldIndex $code -1 'SpawnResource no longer uses V_2'

# Exercise Harmony's real transpiler pipeline without detouring or invoking any game code.
$h = [HarmonyLib.Harmony].Assembly
$gen = [HarmonyLib.PatchProcessor]::CreateILGenerator($method)
$locals = $h.GetType('HarmonyLib.MethodPatcherTools').GetMethod('DeclareOriginalLocalVariables', [Reflection.BindingFlags]'Public,NonPublic,Static').Invoke($null, @($gen,$method))
$copytype = $h.GetType('HarmonyLib.MethodCopier')
$instanceFlags = [Reflection.BindingFlags]'Public,NonPublic,Instance'
$copy = [Activator]::CreateInstance($copytype, $instanceFlags, $null, @($method,$gen,$locals),$null)
$copytype.GetMethod('AddTranspiler', $instanceFlags).Invoke($copy, (, $change))
$finalizer = $copytype.GetMethods($instanceFlags) | Where-Object { $_.Name -eq 'Finalize' -and $_.GetParameters().Length -eq 4 }
$chain = $finalizer.Invoke($copy, @($false,$false,$false,$null))
if ($chain[$index].operand -ne 4) { throw 'Harmony failed to apply the transpiler' }
"PASS Harmony $($h.GetName().Version) MethodCopier with actual game IL"
