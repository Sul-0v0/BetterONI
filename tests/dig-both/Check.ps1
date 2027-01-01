#requires -Version 7.4
param([string]$Assembly="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll",
      [string]$Game='E:\Steam\steamapps\common\OxygenNotIncluded',
      [string]$Source="$PSScriptRoot/../../src/DigBothLayers.cs")
$ErrorActionPreference='Stop'
$managed="$Game/OxygenNotIncluded_Data/Managed"
foreach($dll in '0Harmony','UnityEngine.CoreModule','Assembly-CSharp-firstpass','Assembly-CSharp'){
    [void][Reflection.Assembly]::LoadFrom("$managed/$dll.dll")
}
$mod=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
$type=$mod.GetType('OxygenOptional.DigBothLayers',$true)
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$rewrite=$type.GetMethod('IncludeCoveredWall',$flags)
$find=$type.GetMethod('FindGate',$flags)
$stock=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([DigTool].GetMethod('PlaceDig',$flags))
$at=$find.Invoke($null,@(,$stock))
if($at -lt 5){throw 'Could not recognize original dig filters'}
$before=@(foreach($op in $stock){$op.ToString()})
$result=$rewrite.Invoke($null,@(,$stock))
if($result.Count -ne $stock.Count+3 -or $result[$at].opcode.Name -cne 'ldloc.0' -or
   $result[$at+1].opcode.Name -cne 'ldarg.0' -or $result[$at+2].opcode.Name -cne 'call' -or
   $result[$at+2].operand -ne $type.GetMethod('ExposedOrSelected',$flags)){throw 'Unexpected gate rewrite'}
for($n=0;$n -lt $stock.Count;$n++){
    $pos=if($n -lt $at){$n}else{$n+3}
    if(![object]::ReferenceEquals($stock[$n],$result[$pos]) -or $result[$pos].ToString() -cne $before[$n]){
        throw "Stock instruction or labels changed: $n"
    }
}
foreach($mode in 'duplicate','missing','different filter','changed comparison','changed mask'){
    $test=[Collections.Generic.List[HarmonyLib.CodeInstruction]]::new($stock)
    if($mode -eq 'duplicate'){$test.AddRange($stock)}else{
        $i=switch($mode){
            'missing'{$at-5}
            'different filter'{$stock.FindIndex([Predicate[HarmonyLib.CodeInstruction]]{param($x) $x.operand.Name -eq 'TILES'})}
            'changed comparison'{$at-1}
            'changed mask'{$at+4}
        }
        if($i -lt 0){throw 'No pattern in input'}
        $test[$i]=[HarmonyLib.CodeInstruction]::new([Reflection.Emit.OpCodes]::Nop)
    }
    if($find.Invoke($null,@(,$test)) -ne -1){throw "Failed safe fallback: $mode"}
}
$field=[Diggable].GetField('digTypeFlags')
if([int][Diggable+DiggableType]::Tile -ne 1 -or [int][Diggable+DiggableType]::Backwall -ne 2 -or
   $field.CustomAttributes.AttributeType.Name -notcontains 'Serialize'){throw 'Native serialized dig flags changed'}
$mark=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([Klei.Input.MarkCellDigAction].GetMethod('Dig'))
if($mark.operand.Name -notcontains 'PlaceDig' -or $mark.operand.Name -notcontains 'SetMasterPriority'){throw 'Mark action changed'}
'PASS original dig IL, labels, priorities, serialized flags, five conflict fallbacks'

# Exercise the production predicate with small deterministic grid fixtures. The
# integrated Unity paths, chore transitions and save reload use Probe.cs instead.
$code=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $Source).Path)
$extract=$code.Substring($code.IndexOf('static void Begin('),$code.IndexOf('static int FindGate(')-$code.IndexOf('static void Begin('))
$test=@'
using System;
namespace DigMarkTests {
    enum ObjectLayer {Backwall,ReplacementBackwall}
    class Element {public bool IsSolid=true; public byte hardness=10; public bool barrier=false;}
    static class Diggable { public static bool Undiggable(Element e){return e.barrier;} }
    static class Grid {
        public static readonly Element[] Element={new Element(),new Element()};
        public static readonly object[,] Objects=new object[2,2];
        public static bool IsWorldValidCell(int i){return i>=0&&i<2;}
    }
    class BackwallManager {
        public Element Element=new Element();
        public static BackwallManager[] Wall={new BackwallManager(),new BackwallManager()};
        public static BackwallManager At(int i){return Wall[i];}
    }
    public static class Fixture {
        [ThreadStatic] static int markedCellPlusOne;
'@
$test+=$extract+@'
        static void Expect(bool ok,string name){ if(!ok)throw new Exception(name); }
        public static void Run(){
            int old,inner;
            foreach(int invalid in new[]{-1,2}){
                Begin(invalid,out old);
                Expect(!ExposedOrSelected(false,true,invalid),"bounds");
                End(old);
            }
            Expect(!ExposedOrSelected(false,true,0),"automatic order");
            Begin(0,out old);
            for(int bits=0;bits<16;bits++){
                bool tiles=(bits&1)!=0,walls=(bits&2)!=0,solid=(bits&4)!=0,has=(bits&8)!=0;
                bool native=walls&&has&&!solid;
                bool allowed=walls&&has&&ExposedOrSelected(!solid,tiles,0);
                Expect(allowed==(native || (walls&&tiles&&solid&&has)),"mask "+bits);
            }
            Expect(!ExposedOrSelected(false,true,1),"other cell");
            Begin(1,out inner);
            Expect(ExposedOrSelected(false,true,1),"nested");
            End(inner);
            Expect(ExposedOrSelected(false,true,0),"recovered scope");
            foreach(var e in new[]{Grid.Element[0],BackwallManager.At(0).Element}){
                e.barrier=true;Expect(!ExposedOrSelected(false,true,0),"unobtanium");e.barrier=false;
                e.hardness=255;Expect(!ExposedOrSelected(false,true,0),"impenetrable");
                e.hardness=251;Expect(ExposedOrSelected(false,true,0),"skill gated");
                e.IsSolid=false;Expect(!ExposedOrSelected(false,true,0),"not solid");e.IsSolid=true;
            }
            for(int layer=0;layer<2;layer++){
                Grid.Objects[0,layer]=new object();Expect(!ExposedOrSelected(false,true,0),"built wall");Grid.Objects[0,layer]=null;
            }
            End(old);
            Expect(!ExposedOrSelected(false,true,0),"restored after mark");
        }
    }
}
'@
Add-Type -TypeDefinition $test
[DigMarkTests.Fixture]::Run()
'PASS 16 filter and terrain combinations, protected layers, skill gates, bounds, nested and automatic orders'
