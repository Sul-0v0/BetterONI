#requires -Version 7.4
# Exercise Harmony's real input without installing detours or starting Unity.
param([string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll")
$ErrorActionPreference='Stop'
$managed="$Game/OxygenNotIncluded_Data/Managed"
foreach($dll in '0Harmony','UnityEngine.CoreModule','Assembly-CSharp-firstpass'){
    [void][Reflection.Assembly]::LoadFrom("$managed/$dll.dll")
}
$gameDll=[Reflection.Assembly]::LoadFrom("$managed/Assembly-CSharp.dll")
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$all=[Reflection.BindingFlags]'Static,Instance,Public,NonPublic,DeclaredOnly'
function Test-Fallback([string]$type,[string]$method,[string]$owner,[string]$hook,[string]$operand,[string]$replacement) {
    $original=$gameDll.GetType($type,$true).GetMethod($method,$all)
    $edit=$mod.GetType("OxygenOptional.$owner",$true).GetMethod($hook,$static)
    $stock=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($original)
    $sites=@(for($i=0;$i -lt $stock.Count;$i++) {
        if($stock[$i].operand -is [Reflection.MemberInfo] -and $stock[$i].operand.Name -ceq $operand){ $i }
    })
    if(!$sites.Count){throw "$type.$method missing $operand"}
    $at=if($hook -eq 'AppendReason'){$sites[0]}else{$sites[-1]}
    $stock[$at].labels.Add([HarmonyLib.PatchProcessor]::CreateILGenerator($original).DefineLabel())
    foreach($mode in 'stock','missing','duplicate') {
        $inputCode=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($stock)
        if($mode -eq 'missing'){$inputCode[$at]=[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop)}
        if($mode -eq 'duplicate'){$inputCode.AddRange($stock)}
        $snapshot=@(foreach($op in $inputCode){$op.ToString()})
        $params=@(,$inputCode)
        if($edit.GetParameters().Length -eq 2){$params+=$original}
        $result=$edit.Invoke($null,$params)
        if($inputCode.Count -ne $snapshot.Count){throw "$hook modified input length"}
        for($i=0;$i -lt $inputCode.Count;$i++){
            if($inputCode[$i].ToString() -cne $snapshot[$i]){throw "$hook mutated input at $i"}
        }
        if($mode -eq 'stock'){
            if($replacement -eq 'timer'){$changed=$result[$at-1].operand -ne $stock[$at-1].operand}
            elseif($replacement -eq 'pop'){$changed=$result[$at].opcode -eq [Reflection.Emit.OpCodes]::Pop}
            else{$changed=@($result | Where-Object {$_.operand -is [Reflection.MethodInfo] -and $_.operand.Name -ceq $replacement -and $_.operand.DeclaringType.Assembly -eq $mod}).Count -gt 0}
            if(!$changed){throw "$hook no stock rewrite on $type.$method"}
        } else {
            if($result.Count -ne $inputCode.Count){throw "$hook $mode length changed"}
            for($i=0;$i -lt $result.Count;$i++){
                if(![object]::ReferenceEquals($result[$i],$inputCode[$i])){throw "$hook $mode rewrote $i"}
            }
        }
    }
    "PASS $type.$method -> $hook, stock and two fallback cases"
}
Test-Fallback NotificationScreen_TemporaryActions CreateCameraReturnActionButton ColonyChanges Lifetime SetLifetime timer
Test-Fallback CreatureCalorieMonitor InitializeStates ColonyChanges Hunger ToggleNotification pop
Test-Fallback IdleCellQuery IsMatch IdleWander PreferComfort GetFlags Prefer
Test-Fallback TimeOfDay UpdateVisuals ViewQuality Visuals SetGlobalVector NightVector
Test-Fallback RoomDetails AppendRoomDetailString PeopleQuality AppendReason op_Implicit ReasonLine
Test-Fallback AllResourcesScreen RefreshRows ProductionInventory UseLiveTools GetTotalAmount Total
Test-Fallback PinnedResourcesPanel RefreshLine ProductionInventory UseLiveTools GetAmount Available
Test-Fallback SelectedRecipeQueueScreen GetIngredientDescription ProductionInventory UseLiveTools GetAmount Recipe
Test-Fallback ComplexFabricatorSideScreen HasAllRecipeRequirements ProductionInventory UseLiveTools GetAmountWithoutTag Filtered
foreach($name in 'RefreshToggleContents','IsEnoughMass','SetToggleBGImage','AutoSelectAvailableMaterialInternal'){
    Test-Fallback MaterialSelector $name NaturalSeeds PickerCost GetAmount Amount
}
Test-Fallback Constructable OnSpawn NaturalSeeds SiteMaterial GetElement OrderElement
Test-Fallback BuildingDef Instantiate NaturalSeeds SiteMaterial GetElement DefinitionElement
foreach($t in 'MegaBrainTank+States','MegaBrainTank+States+<>c'){
    foreach($m in $gameDll.GetType($t,$true).GetMethods($all)) {
        if(!$m.Name.StartsWith('<InitializeStates>')){ continue }
        $ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($m)
        if(!($ops | Where-Object {$_.operand -is [Reflection.FieldInfo] -and $_.operand.Name -ceq 'Oxygen'})){ continue }
        Test-Fallback $t $m.Name ProductionDream SelectGas Oxygen CurrentTag
        if($t -eq 'MegaBrainTank+States'){
            Test-Fallback $t $m.Name ProductionDream OptionalGas Oxygen GasSatisfied
        }
    }
}
