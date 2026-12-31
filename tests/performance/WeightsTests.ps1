#requires -Version 7.0
param(
    [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot\..\..\package\OxygenOptional\OxygenOptional.dll",
    [string]$BaselineSource,
    [string]$Mods=(Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Klei\OxygenNotIncluded\mods\Steam')
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$work=Join-Path $root 'work\perf-next\weights'
[void][IO.Directory]::CreateDirectory($work)
$managed=Join-Path $Game 'OxygenNotIncluded_Data\Managed'
function Invoke-WeightFixture([string]$Source,[string]$Mode) {
    $exe=Join-Path $work "WeightsTests-$Mode.exe"
    $cs='InfoCardWeights','ItemWeights','WeightReading','WeightStorage' | ForEach-Object { "$Source\$_.cs" }
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /codepage:65001 /optimize+ "/define:$Mode" "/out:$exe" "/reference:$managed\0Harmony.dll" @cs "$PSScriptRoot\WeightsTests.cs"
    if ($LASTEXITCODE) { throw 'Weight test compilation failed' }
    "Offline fixture ($Mode)"
    & $exe "$managed\0Harmony.dll"
    if ($LASTEXITCODE) { throw 'Weight test failed' }
}
# Optional path to the unmodified ff7edde src directory.
if ($BaselineSource) { Invoke-WeightFixture $BaselineSource BASELINE }
Invoke-WeightFixture "$root\src" CANDIDATE

# Inspect the candidate against real stock IL and standalone Better Info Cards.
foreach ($dll in '0Harmony','UnityEngine.CoreModule','Assembly-CSharp-firstpass','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$dll.dll")
}
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$target=$mod.GetType('OxygenOptional.ItemWeights',$true)
function Get-WeightCode($name,$edit,[switch]$Drift) {
    $method=[SimpleInfoScreen].GetMethod($name,$static)
    $gen=$null
    $original=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method,[ref]$gen)
    if ($Drift) {
        $index=$original.FindIndex([Predicate[HarmonyLib.CodeInstruction]]{param($i) $i.operand.Name -eq 'lastPEInstance'})
        $original.Insert($index-2,[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop))
    }
    return ,$target.GetMethod($edit,$static).Invoke($null,@($original,$gen,$method))
}
$method=[SimpleInfoScreen].GetMethod('BuildDisplayStrings',$static)
$original=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
$one=$target.GetMethod('StoredItem',$static).Invoke($null,@($original,$method))
$tip=$one.FindIndex([Predicate[HarmonyLib.CodeInstruction]]{param($i) $i.operand.Name -eq 'SingleTip'})
if ($tip -lt 2 -or $one[$tip-2].opcode.Name -ne 'ldarg.0' -or $one[$tip-1].opcode.Name -ne 'ldarg.1') {
    throw 'Stock component arguments not forwarded'
}
foreach ($drift in $false,$true) {
    $code=Get-WeightCode RefreshStoragePanel StoredGroups -Drift:$drift
    $call=$code.FindIndex([Predicate[HarmonyLib.CodeInstruction]]{param($i) $i.operand.Name -eq 'Collect'})
    if ($call -lt 5 -or $code[$call-2].operand.LocalType -ne [PrimaryElement] -or
        $code[$call-5].operand.Name -ne 'lastPEInstance') { throw 'Wrong placement of grouped storage collection' }
    if ($drift) {
        if ($code[$call-1].opcode.Name -ne 'ldnull') { throw 'Did not fall back on drift' }
    } elseif ($code[$call-1].operand.LocalType -ne [KPrefabID] -or
        $code[$call-1].operand -ne $code[$call-9].operand) { throw 'Wrong KPrefabID forwarded' }
    if ($code[-1].opcode.Name -ne 'ret' -or $code[-2].operand.Name -ne 'Release' -or
        $code[-3].operand -ne $code[$call-4].operand) { throw 'Buffer not returned at stock exit' }
}
'PASS real storage component locals and fallback on modified IL'
$bic=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$Mods\1960947963\BetterInfoCards.dll"))
$adapter=$mod.GetType('OxygenOptional.InfoCardWeights',$true)
$draw=$adapter.GetMethod('Bind',$static).Invoke($null,(,$bic))
$type=$draw.DeclaringType
$card=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($type)
$field=$type.GetField('textInfos')
$dict=[Activator]::CreateInstance($field.FieldType)
$field.SetValue($card,$dict)
if (![object]::ReferenceEquals($adapter.GetField('readTextInfos',$static).GetValue($null).Invoke($card),$dict) -or
    $null -ne $adapter.GetField('readSelectable',$static).GetValue($null).Invoke($card)) { throw 'BIC binding failed' }
$original=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($draw)
$gen=[HarmonyLib.PatchProcessor]::CreateILGenerator($draw)
$code=$adapter.GetMethod('AddRow',$static).Invoke($null,@($original,$gen))
$n=0
foreach ($i in $code) { if ($n -lt $original.Count -and [object]::ReferenceEquals($i,$original[$n])) { ++$n } }
if ($n -ne $original.Count -or $code.Count -ne $n+12) { throw 'Standalone draw order changed' }
"PASS standalone $($bic.FullName), field access and all $n original draw instructions"
