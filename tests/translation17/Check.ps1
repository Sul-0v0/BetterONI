#requires -Version 7.4
param(
    [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
    [string]$Assembly="$PSScriptRoot\..\..\package\OxygenOptional\OxygenOptional.dll",
    [string]$MoveThisHere,
    [string]$NoManualDelivery
)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'OxygenNotIncluded_Data\Managed'
foreach($name in '0Harmony','Assembly-CSharp-firstpass','Assembly-CSharp'){
    [void][Reflection.Assembly]::LoadFrom("$managed\$name.dll")
}
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$type=$mod.GetType('OxygenOptional.ModLanguage',$true)
$hauling=$mod.GetType('OxygenOptional.HaulingLanguage',$true)
$actions=$hauling.GetMethod('Actions',$flags)
$languages=$type.GetMethod('Supported',$flags)
$title=$type.GetMethod('Title',$flags)
$sites=$type.GetField('sites',$flags).GetValue($null)
$translate=$type.GetMethod('Translate',$flags)
foreach($language in 'zh_klei','en','',$null,'zh','zh-Hant','fr','ja','ru'){
    $expected=[string]::IsNullOrEmpty($language) -or $language -cin 'zh_klei','en'
    if($languages.Invoke($null,(,$language)) -ne $expected){throw "Unexpected language match [$language]"}
}
'PASS simplified Chinese and English including empty code, other game localizations preserved'

$method=$hauling.GetMethod('Actions',$flags)
$body=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new()
if($MoveThisHere){
    $peer=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $MoveThisHere).Path)
    $method=$peer.GetType('MoveThisHere.HaulingPoint',$true).GetMethod('OnRefreshUserMenu',[Reflection.BindingFlags]'Instance,NonPublic,Public')
    $body=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)
} else {
    foreach($s in 'Enable Auto-Drop','Disable Auto-Drop','Enable Auto-Spill','Disable Auto-Spill'){
        $body.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldstr,$s))
    }
}
$body.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Ldstr,'Other localization'))
$body.Add([HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop))
foreach($zh in $true,$false) {
    $labels=$actions.Invoke($null,(,$zh))
    $sites[$method]=$labels
    $edited=$translate.Invoke($null,@($body,$method))
    if($edited.Count -ne $body.Count){throw 'Added or removed runtime instructions'}
    $count=0
    for($i=0;$i -lt $body.Count;$i++){
        $before=$body[$i]; $after=$edited[$i]
        if($before.opcode -ne [Reflection.Emit.OpCodes]::Ldstr -or !$labels.ContainsKey($before.operand)){
            if(![object]::ReferenceEquals($before,$after)){throw "Unexpected edit at $i"}
            continue
        }
        if($after.opcode -ne $before.opcode -or $after.operand -cne $labels[$before.operand] -or
           $after.blocks.Count -ne $before.blocks.Count -or $after.labels.Count -ne $before.labels.Count){
            throw "Unsafe edit at $i"
        }
        if($before.operand -cmatch '^(Enable|Disable) Auto-(Drop|Spill)$'){
            $count++
            $on=$Matches[1] -ceq 'Disable'
            $prefix=if(!$zh){"Auto-$($Matches[2]): "}elseif($Matches[2] -eq 'Drop'){'满载自动移除：'}else{'移除时释放：'}
            $state=if($on){if($zh){'开启'}else{'On'}}else{if($zh){'关闭'}else{'Off'}}
            $color=if($on){'#96D4B8'}else{'#FF9087'}
            if($after.operand -cne "$prefix<color=$color>$state</color>"){throw "Incorrect current state $($after.operand)"}
            if($zh -and ($after.operand -replace '<[^>]+>','').Length -gt 9){throw "Hauling Point button too long: $($after.operand)"}
        }
    }
    if($count -ne 4){throw 'Could not locate all four original toggles'}
    [void]$sites.Remove($method)
}
'PASS both languages and all four states, foreign text and control flow preserved, no runtime instructions added'

foreach($row in @(
    @('MoveThisHere','Move This Here','小纸箱'),
    @('Sanchozz.ONIMods.NoManualDelivery','No Manual Delivery','禁止手动搬运'),
    @('Sanchozz.ONIMods.NoManualDelivery','Other translation','Other translation'),
    @('Aze.SuppressNotifications','Suppress Notifications','隐藏提示'),
    @('Aze.SuppressNotifications','Other translation','Other translation'),
    @('Other','Suppress Notifications','Suppress Notifications'),
    @('MoveThisHere','Other translation','Other translation'),
    @('MoveThisHere','Move This Here (!)','Move This Here (!)'),
    @('Other','Move This Here','Move This Here'),
    @('PeterHan.ResearchQueue','Research Queue','研究队列'),
    @('testMod','Other','Other'))){
    if($title.Invoke($null,@($row[0],$row[1])) -cne $row[2]){throw "Unexpected title for $row"}
}
'PASS title requires both the static ID and untouched original label'

# Keep a second copy of the same text under a different key to catch broad replacements.
$registry=$type.GetMethod('Registered',$flags)
$key='STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.NAME'
$original='<link="HAULINGPOINT">Hauling Point</link>'
$chinese='<link="HAULINGPOINT">小纸箱</link>'
[Strings]::Add($key,$original)
[Strings]::Add('TEST.UNRELATED',$original)
$registry.Invoke($null,@($key,$original,$chinese))
if([Strings]::Get($key).String -cne $chinese -or [Strings]::Get('TEST.UNRELATED').String -cne $original){throw 'Wrong building text'}
[Strings]::Add($key,'Other translation')
$registry.Invoke($null,@($key,$original,$chinese))
if([Strings]::Get($key).String -cne 'Other translation'){throw 'Overwrote foreign name'}
'PASS exact building registration keeps the link and existing translations'

# Isolated fields exercise peer localization without any external mod DLL.
$builder=[Reflection.Emit.AssemblyBuilder]::DefineDynamicAssembly([Reflection.AssemblyName]::new('TranslationPeerTest'),
    [Reflection.Emit.AssemblyBuilderAccess]::Run)
$module=$builder.DefineDynamicModule('Peer')
$stub=$module.DefineType('Peer.Options',[Reflection.TypeAttributes]::Public)
[void]$stub.DefineField('NAME',[LocString],[Reflection.FieldAttributes]'Public,Static')
$peerType=$stub.CreateType()
$peerName=$peerType.GetField('NAME')
$field=$type.GetMethod('Field',$flags)
$key='TEST.OPTIONS.NAME'
$peerName.SetValue($null,[LocString]::new('Foreign text',$key))
[Strings]::Add($key,'Stock text')
$field.Invoke($null,@($peerType,'NAME','Stock text','修正'))
if($peerName.GetValue($null).text -cne 'Foreign text' -or [Strings]::Get($key).String -cne 'Stock text'){throw 'Existing field translation was lost'}
$peerName.SetValue($null,[LocString]::new('Stock text',$key))
[Strings]::Add($key,'Foreign text')
$field.Invoke($null,@($peerType,'NAME','Stock text','修正'))
if($peerName.GetValue($null).text -cne 'Stock text' -or [Strings]::Get($key).String -cne 'Foreign text'){throw 'Existing keyed translation was lost'}
[Strings]::Add($key,'Stock text')
$field.Invoke($null,@($peerType,'NAME','Stock text','修正'))
if($peerName.GetValue($null).text -cne '修正' -or [Strings]::Get($key).String -cne '修正' -or
    $peerName.GetValue($null).key.String -cne $key){throw 'Peer localization field and registry differ'}
'PASS keyed peer text and PLib registry stay in sync, existing translations win'

$manualTip=$type.GetMethod('ManualTip',$flags)
$stock='允许复制人手动管理这些存储材料'
foreach($tail in '',("`n"+'★ 优先由<style="KKeyword">自动清扫器</style>处理。'),"`n• 已有翻译"){
    $text=$stock+$tail
    $store=$manualTip.Invoke($null,@('Automatable_Store',$text))
    $take=$manualTip.Invoke($null,@('Automatable_Pikup',$text))
    if($store -cne ('允许复制人将物品存入此建筑，不影响取走。'+$tail) -or
       $take -cne ('允许复制人从此建筑取走物品，不影响存入。'+$tail)){throw 'Manual operation direction or smart mode changed'}
    if($manualTip.Invoke($null,@('Other',$text)) -cne $text -or
       $manualTip.Invoke($null,@('Automatable_Store',('已有翻译'+$tail))) -cne ('已有翻译'+$tail)){throw 'Overwrote another tooltip'}
}
'PASS manual storage and pickup are distinct with or without smart mode, preserving rich text and other translations'

if($NoManualDelivery){
    $asm=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $NoManualDelivery).Path)
    $root=$asm.GetType('NoManualDelivery.STRINGS',$true)
    [LocString]::CreateLocStringKeys($root,'NoManualDelivery.')
    $options=$root.GetNestedType('OPTIONS')
    $type.GetMethod('ManualText',$flags).Invoke($null,(,$root))
    $hint=$root.GetField('AUTOMATABLE_TOOLTIP').GetValue($null).text
    if($hint -cnotlike '*{SOLIDTRANSFERARM}*超时*复制人*'){throw "Unexpected smart mode hint $hint"}
    # Model the peer's copy between loading the .po and generating PLib keys.
    $storeDefault=$options.GetNestedType('CHORESDEFAULT').GetField('NAME').GetValue($null)
    $pickup=$options.GetNestedType('ITEMSDEFAULT').GetField('NAME')
    $key=$pickup.GetValue($null).key.String
    $pickup.SetValue($null,[LocString]::new($storeDefault.text,$key))
    $defaults=$type.GetMethod('ManualDefaults',$flags)
    [Strings]::Add($key,'已有翻译')
    $defaults.Invoke($null,(,$root))
    if([Strings]::Get($key).String -cne '已有翻译' -or $pickup.GetValue($null).text -cne $storeDefault.text){throw 'Replaced an existing pickup translation'}
    [Strings]::Add($key,'')
    $defaults.Invoke($null,(,$root))
    [LocString]::CreateLocStringKeys($options,'STRINGS.NOMANUALDELIVERY.')
    $prefix='STRINGS.NOMANUALDELIVERY.OPTIONS.'
    foreach($child in $options.GetNestedTypes()){
        foreach($f in $child.GetFields()){
            if($f.FieldType -ne [LocString]){continue}
            $value=$f.GetValue($null)
            if($value.text -cnotmatch '[一-龥]' -or [Strings]::Get($prefix+$child.Name+'.'+$f.Name).String -cne $value.text){throw "Untranslated option $($child.Name).$($f.Name)"}
        }
    }
    if([Strings]::Get($prefix+'CHORESDEFAULT.NAME').String -cnotlike '*存入*' -or
       [Strings]::Get($prefix+'ITEMSDEFAULT.NAME').String -cnotlike '*取走*' -or
       [Strings]::Get($prefix+'LABEL.NAME').String -cnotlike '*{ALLOWMANUALBUTTON}*{SOLIDTRANSFERARM}*存入*取走*'){throw 'Ambiguous smart mode options'}
    'PASS No Manual Delivery side panel, options, keywords, separate defaults and foreign pickup translation'
}

$native=$mod.GetType('OxygenOptional.ChineseText',$true)
$tokens=$native.GetMethod('SameTokens',$flags)
$nativeBody=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($native.GetMethod('AfterInitialize',$flags))
$strings=@($nativeBody | Where-Object opcode -eq ([Reflection.Emit.OpCodes]::Ldstr) | ForEach-Object operand)
$vent='This geo vent is ready to recieve materials'
$wire='The <style="KKeyword">Power</style> provided by the the small <style="KKeyword">Output</style> will be limited to {0}.'
foreach($pair in @(@($vent,$vent.Replace('recieve','receive')),@($wire,$wire.Replace('the the','the')))){
    if($pair[0] -cnotin $strings -or $pair[1] -cnotin $strings -or !$tokens.Invoke($null,$pair)){throw 'English text changed beyond spelling'}
}
if($tokens.Invoke($null,@($wire,$wire.Replace('{0}','{1}'))) -or $tokens.Invoke($null,@($wire,$wire.Replace('KKeyword','Other')))){
    throw 'Invalid placeholder or rich text accepted'
}
'PASS English spelling fixes preserve original formatting and placeholders'
