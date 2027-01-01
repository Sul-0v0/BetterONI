#requires -Version 7.0
param(
    [string]$DLL="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll",
    [string]$Cecil
)
$ErrorActionPreference='Stop'
if(!$Cecil){
    $Cecil=Get-ChildItem "$HOME/AppData/Local/oni-moono/versioned/player/*/Mono.Cecil.dll" -File -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if(!$Cecil){throw 'Supply the path to Mono.Cecil.dll using -Cecil.'}
[void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Cecil).Path)
$mod=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $DLL).Path)
try{
    $asm=$mod.MainModule
    $names='NaturalSeeds','NaturalSeedConfig','HexalentPlan','FallingSandOrders','NeuralVacillator','NeuralDialog'
    foreach($name in $names){
        $type=$asm.GetType("OxygenOptional.$name")
        if(!$type){throw "Missing $name"}
        foreach($owner in $asm.GetTypes().Where({$_.FullName -eq $type.FullName -or $_.FullName.StartsWith($type.FullName+'/')})){
            if($owner.Methods.Name -match '^(Update|LateUpdate|FixedUpdate|Sim\d+ms|Render\d+ms)$'){throw "Polling update on $owner"}
            foreach($method in $owner.Methods){
                if(!$method.HasBody){continue}
                foreach($op in $method.Body.Instructions){
                    if([string]$op.Operand -match 'UnityEngine.Object::FindObjects|::FindGameObjectsWithTag|Grid::CellCount|::StartCoroutine|::InvokeRepeating'){
                        throw "Global scan or recurring task in $method"
                    }
                }
            }
        }
        "PASS $name has no recurring simulation hook, scene scan, or frame loop"
    }
    if($asm.AssemblyReferences.Name -match 'WildPlanting|FallingSand|ChooseNeuralVacillator'){throw 'Workshop DLL dependency'}
    foreach($pair in @(@('FallingSandOrders','Unstable','Element::get_IsUnstable'),@('FallingSandOrders','Settled','DigTool::PlaceDig'),@('FallingSandOrders','Settled','Prioritizable::SetMasterPriority'),
        @('FallingSandOrders','Mined','GetComponent<MinionIdentity>'),@('NaturalSeeds','DeliveryOnly','::ScheduleNextGameTick'),
        @('NaturalSeeds','Finish','PlantableSeed::TryPlant'),@('NeuralVacillator/Reward','Grant','Traits::Add'),
        @('NeuralVacillator/Reward','Refresh','Traits::HasTrait'),@('NeuralDialog','Open','::pause$'))){
        $owner=$asm.GetType("OxygenOptional.$($pair[0])")
        $method=$owner.Methods.Where({$_.Name -eq $pair[1]})
        if($method.Count -ne 1 -or @($method[0].Body.Instructions | Where-Object {[string]$_.Operand -match $pair[2]}).Count -ne 1){
            throw "Unexpected signature $pair"
        }
        "PASS $pair"
    }
    "PASS no external reference mod binaries required"
} finally {$mod.Dispose()}
