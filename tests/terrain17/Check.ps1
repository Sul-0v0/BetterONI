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
$type=$mod.GetType('OxygenOptional.NaturalTerrain',$true)
$amount=$mod.GetType('OxygenOptional.NaturalTerrainMass',$true)
if($mod.GetReferencedAssemblies().Name -contains 'NaturalConstruction'){throw 'Workshop mod dependency'}

$art=$mod.GetType('OxygenOptional.NaturalTerrainArt',$true)
foreach($name in 'NaturalTileIcon','NaturalWallIcon'){
    $resource="OxygenOptional.Terrain.$name.png"
    $stream=$mod.GetManifestResourceStream($resource)
    if(!$stream){throw "Missing $resource"}
    try {$actual=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash}finally{$stream.Dispose()}
    if($actual -ne (Get-FileHash -LiteralPath "$PSScriptRoot/../../assets/Terrain/$name.png").Hash){
        throw "Stale embedded sprite $name"
    }
}
foreach($name in 'PlanIcon','FavoriteIcon','FacadeIcon'){
    $calls=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($art.GetMethod($name,$flags)).operand.Name
    if($calls -notcontains 'Icon' -or $calls -contains 'Badge'){throw "Unexpected menu icon path $name"}
}
'PASS natural terrain menu PNGs, plan, favorite and facade bindings'

foreach($item in @(@('OONaturalTile',$false,2000),@('OONaturalWall',$true,250))){
    $id,$wall,$mass=$item
    if(!$type.GetMethod('Own',$flags).Invoke($null,@($id)) -or
        $amount.GetMethod('Default',$flags).Invoke($null,@($wall)) -ne $mass){throw "Wrong definition $id"}
    $config=$mod.GetType('OxygenOptional.NaturalTerrain'+$(if($wall){'Wall'}else{'Tile'})+'Config',$true)
    if($config.BaseType.Name -ne 'IBuildingConfig'){throw "Invalid building type $id"}
    foreach($tileOn in @($false,$true)){
        foreach($wallOn in @($false,$true)){
            $type.GetField('tileEnabled',$flags).SetValue($null,$tileOn)
            $type.GetField('wallEnabled',$flags).SetValue($null,$wallOn)
            $expected=if($wall){$wallOn}else{$tileOn}
            if($type.GetMethod('Enabled',$flags).Invoke($null,@($wall)) -ne $expected){throw "Coupled toggle $id"}
        }
    }
    foreach($name in 'DoPostConfigurePreview','DoPostConfigureUnderConstruction'){
        $body=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($config.GetMethod($name))
        if(!($body.operand.Name -match '^(Setup|Site)$')){throw "Missing preview for $id"}
    }
    if(([HarmonyLib.PatchProcessor]::GetOriginalInstructions($config.GetMethod('DoPostConfigureComplete'))).Count -ne 1){
        throw "Unexpected component on finished terrain $id"
    }
    "PASS $id independent toggle, $mass kg, temporary art"
}
# Use the real stock recipe and game tags. These tests never start a scene
# or call Unity methods on the uninitialized serialized data holder.
$orderType=$mod.GetType('OxygenOptional.NaturalTerrainOrder',$true)
$sites=$amount.GetField('sites',$flags).GetValue($null)
$kg=$orderType.GetField('kilograms',[Reflection.BindingFlags]'Instance,NonPublic')
if($kg.CustomAttributes.AttributeType.FullName -notcontains 'KSerialization.Serialize'){throw 'Mass not persisted'}
if($orderType.GetField('material',[Reflection.BindingFlags]'Instance,NonPublic').CustomAttributes.AttributeType.FullName -notcontains 'KSerialization.Serialize'){
    throw 'Material not persisted'
}
$install=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($amount.GetMethod('Install',$flags))
if($install.operand -notcontains 'Instantiate' -or $install.operand -notcontains 'Capture'){
    throw 'Orders must record their mass before the next tick'
}
$ctor=$gameLib.GetType('Constructable',$true)
$orderFlags=[Reflection.BindingFlags]'Instance,NonPublic,Public,DeclaredOnly'
$getTags=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($ctor.GetMethod('get_SelectedElementsTags',$orderFlags))
if($getTags.operand.Name -notcontains 'selectedElementsTags' -or $getTags.opcode.Name -contains 'newarr'){
    throw 'Selected tags no longer retain order identity'
}
foreach($m in 'OnSpawn','ClearMaterialNeeds'){
    $body=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($ctor.GetMethod($m,$orderFlags))
    if($body.operand.Name -notcontains 'GetAllIngredients' -or $body.operand.Name -notcontains 'UpdateNeed'){
        throw "Game construction demand flow changed in $m"
    }
}
$first=[Tag[]]@([Tag]::new('Dirt'))
$second=[Tag[]]@([Tag]::new('Dirt'))
$menu=[Tag[]]@([Tag]::new('Dirt'))
foreach($tags in ($first,$second)){
    $data=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($orderType)
    $kg.SetValue($data,$(if([object]::ReferenceEquals($first,$tags)){1250}else{50}))
    $sites.Add($tags,$data)
}
$recipe=[Recipe]::new()
$recipe.Result=[Tag]::new('OONaturalTile')
foreach($manual in 50,9900,-1,149,1250){
    $amount.GetMethod('Set',$flags).Invoke($null,@($false,$manual))
    if($amount.GetMethod('Get',$flags).Invoke($null,@($true)) -ne 250){throw 'Tile slider changed walls'}
    $clamped=[Math]::Clamp($manual,1,5000)
    foreach($tags in ($first,$second,$menu)){
        $parts=[Recipe+Ingredient[]]@([Recipe+Ingredient]::new($tags[0],[single]2000))
        $amount.GetMethod('Quantity',$flags).Invoke($null,@($recipe,$tags,$parts))
        $expected=if([object]::ReferenceEquals($first,$tags)){1250}elseif([object]::ReferenceEquals($second,$tags)){50}else{$clamped}
        if($parts[0].amount -ne $expected){throw "Changed previous reservation, expected $expected"}
    }
}
$amount.GetMethod('Reset',$flags).Invoke($null,@($false))
if($amount.GetMethod('IsManual',$flags).Invoke($null,@($false)) -or
    $amount.GetMethod('Get',$flags).Invoke($null,@($false)) -ne 2000){throw 'Reset did not restore startup mass'}
'PASS independent 1250 and 50 kg same-material orders, selection, limits and reset'
foreach($name in 'Tile','ExteriorWall','OONaturalSeed','NC_NaturalTile','NC_NaturalBackwall','OONaturalTile2',''){
    if($type.GetMethod('Own',$flags).Invoke($null,@($name))){throw "Intercepted another building $name"}
}
function Get-TerrainCalls([string]$name){
    $code=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($type.GetMethod($name,$flags))
    foreach($op in $code){
        if($op.operand -is [Reflection.MethodInfo]){$op.operand.Name}
    }
}
$finish=@(Get-TerrainCalls Finish)
$place=$finish.IndexOf('Place')
foreach($check in 'Own','Enabled','Vacant','Suitable','GetAmountAvailable','get_Temperature','GetPercentOfDisease'){
    if($finish.IndexOf($check) -lt 0 -or $finish.IndexOf($check) -ge $place){throw "Missing precondition $check"}
}
if($finish.IndexOf('ConsumeIgnoringDisease') -le $place -or $finish -contains 'ConsumeAllIgnoringDisease' -or
    $finish -notcontains 'ReturnStored' -or $finish -notcontains 'DeleteObject'){throw 'Invalid handoff or refund'}
foreach($check in 'SetBackwallData','ReplaceAndDisplaceElement'){
    if((Get-TerrainCalls Place) -notcontains $check){throw "Missing native simulation operation $check"}
}
if((Get-TerrainCalls Cancel) -notcontains 'ReturnStored' -or (Get-TerrainCalls Refund) -notcontains 'ReturnStored' -or
    (Get-TerrainCalls Prepare) -notcontains 'ScheduleNextGameTick'){throw 'Lost cancellation or reload refund'}
if((Get-TerrainCalls Instant) -notcontains 'IsValidPlaceLocation'){throw 'Instant build bypasses placement checks'}
if($type.GetMethods($flags).Name -match '^(Update|LateUpdate|FixedUpdate|Sim\d+ms|Render\d+ms)$'){throw 'Unexpected polling'}
foreach($m in 'UnmarkArea','FinishConstruction','OnSpawn','OnCancel'){
    if(!$gameLib.GetType('Constructable',$true).GetMethod($m,[Reflection.BindingFlags]'Instance,NonPublic,Public,DeclaredOnly')){
        throw "Stock game method missing $m"
    }
}
'PASS reserved IDs, native simulation, material checks, refunds, placement, no polling'
