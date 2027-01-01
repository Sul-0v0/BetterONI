#requires -Version 7.4
# Compile the real catalog, installers and callbacks in memory. Record Harmony
# registrations without starting Unity or patching any game assembly.
$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot '../../src'
function Get-RuleFragment([string]$file,[string]$start,[string]$stop) {
    $source=[IO.File]::ReadAllText("$src/$file.cs")
    $a=$source.IndexOf($start,[StringComparison]::Ordinal)
    $b=if($stop){$source.IndexOf($stop,[StringComparison]::Ordinal)}else{$source.LastIndexOf('}')}
    if($a -lt 0 -or $b -le $a){throw "Cannot find source fragment in $file"}
    $source.Substring($a,$b-$a)
}
$parts=@(
    Get-RuleFragment Settings 'internal static class LegacyLiquidCatalog' 'internal static class Store'
    Get-RuleFragment RanchCatalog 'internal sealed class RanchCatalog'
    Get-RuleFragment SpringLimits 'internal static class SpringLimits'
    (Get-RuleFragment RuleLogistics 'internal static class RuleLogistics' 'static void AddLimit')+'}'
    (Get-RuleFragment RuleFarming 'internal static class RuleFarming' 'static void OnHatch')+'}'
)
$fixture=@'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
// The conveyor transpiler that sets packetRule is outside this fixture.
#pragma warning disable CS0649
namespace OptInRules {
    static class Entry { public static void Attempt(string name,Action a){a();} }
    static class DlcManager {
        public static bool dlc=true;
        public static bool IsExpansion1Active(){return dlc;}
        public static bool IsContentSubscribed(string id){return dlc;}
    }
    static class MenuText { public static bool English=>false; public static string T(string s)=>s; }
    static class Debug { public static void LogWarning(string message){} }
    static class Mathf { public static bool Approximately(float a,float b)=>Math.Abs(a-b)<.000001f; }
    class HarmonyMethod {
        public int priority;
        public MethodInfo hook;
        public HarmonyMethod(Type owner,string name){ hook=owner.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static); }
    }
    static class Priority { public const int Last=0; }
    class AccessTools {
        internal string name;
        internal bool IsStatic=>true;
        internal Type ReturnType=>typeof(GameObject);
        internal static AccessTools DeclaredMethod(Type owner,string name,Type[] args=null)=>new AccessTools{name=name};
    }
    class Harmony:Dictionary<string,MethodInfo> {
        public void Patch(AccessTools target,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod transpiler=null) {
            Add(target.name,(prefix??postfix??transpiler).hook);
        }
        public object[] Run(string method,params object[] args){this[method].Invoke(null,args);return args;}
    }
    class SolidConduitConsumer{} class SolidConduitOutboxConfig{} class AutoMiner{} class BuildingTemplates{}
    class CargoBay {public enum CargoType {}} class BaseHatchConfig{} class Diet { public class Info{} }
    class EntityTemplates{} class Tag { public string Name; }
    class KPrefabID { public Tag PrefabTag=new Tag(); }
    class GameObject {
        public readonly Dictionary<Type,object> components=new Dictionary<Type,object>();
        public T GetComponent<T>() where T:class =>components.TryGetValue(typeof(T),out var item)?(T)item:null;
        public void Id(string id){components[typeof(KPrefabID)]=new KPrefabID{PrefabTag=new Tag{Name=id}};}
    }
    class CargoBayCluster:GameObject {
        public int reads;
        public float capacity,limit;
        public float MaxCapacity {get {reads++;return capacity;}}
        public float UserMaxCapacity {get {reads++;return limit;} set {limit=value;}}
    }
    class Crop { public class CropVal {public float cropDuration;} public CropVal cropVal=new CropVal(); }
    struct ConsumeInfo { public Tag tag; public float massConsumptionRate; }
    class GeyserConfigurator {
        internal class GeyserInstanceConfiguration {
            public class Kind {public string id; public float maxPressure=5f;}
            public Kind geyserType=new Kind();
            public float maxPressureModifier=0f;
            public GeyserInstanceConfiguration GetModifier()=>this;
        }
    }
    class Geyser:GameObject {
        public enum ModificationMethod {Percentages}
        public static ModificationMethod maxPressureModificationMethod=>ModificationMethod.Percentages;
        public GeyserConfigurator.GeyserInstanceConfiguration configuration=new GeyserConfigurator.GeyserInstanceConfiguration();
    }
    class Descriptor { public enum DescriptorType {Effect} public Descriptor(string a,string b,DescriptorType c,bool d){} }
    class Studyable {public bool Studied=true;} class ElementEmitter {public float maxPressure=10f;}
    public static class Verification {
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static Harmony Install(Settings values,params string[] names) {
            var h=new Harmony();
            SpringLimits.Install(h,values);
            RuleLogistics.Install(h,values);
            RuleFarming.Install(h,values);
            Require(h.Count==names.Length && Array.TrueForAll(names,n=>h.ContainsKey(n)),
                "Expected "+string.Join(",",names)+" got "+string.Join(",",h.Keys));
            return h;
        }
        public static void Run() {
            Install(new Settings());
            var s=new Settings();
            s.Set("GeyserKg_steam",100);
            var hooks=Install(s,"GetMaxPressure","CollectDescriptors");
            var vent=new Geyser();
            vent.components[typeof(Studyable)]=new Studyable();
            vent.components[typeof(ElementEmitter)]=new ElementEmitter();
            foreach(string id in new[]{"hot_steam","steam","third_party",null}) {
                vent.configuration.geyserType.id=id;
                var labels=new List<Descriptor>();
                hooks.Run("CollectDescriptors",vent,labels);
                float pressure=(float)hooks.Run("GetMaxPressure",vent.configuration,5f)[1];
                Require(labels.Count==(id=="steam"?1:0) && pressure==(id=="steam"?10f:5f),"vent "+id);
            }
            s=new Settings();
            s.Set("SolidCargoBaySmallKg",24000);
            hooks=Install(s,"ExtendBuildingToClusterCargoBay","OnSpawn");
            var bay=new CargoBayCluster{capacity=27000f,limit=32000f};
            bay.Id("CargoBayCluster");
            hooks.Run("OnSpawn",bay);
            Require(bay.reads==0 && bay.limit==32000f,"unselected bay");
            bay.Id("SolidCargoBaySmall");
            hooks.Run("OnSpawn",bay);
            Require(bay.limit==32000f,"foreign capacity");
            bay.capacity=(float)hooks.Run("ExtendBuildingToClusterCargoBay",bay,12000f)[1];
            hooks.Run("OnSpawn",bay);
            Require(bay.capacity==24000f && bay.limit==24000f,"selected capacity");
            bay.limit=8000f;
            hooks.Run("OnSpawn",bay);
            Require(bay.limit==8000f,"preserve lower limit");
            DlcManager.dlc=false;
            s.Set("SwampHarvestPlantSupplyDirtyWater",200);
            s.Set("GeyserKg_liquid_sulfur",2000);
            Install(s);
            DlcManager.dlc=true;
            const string water="ExtendPlantToIrrigated",dirt="ExtendPlantToFertilizable";
            int inputs=0;
            foreach(var o in Option.All) {
                if(o.Category!=Categories.Farming || !o.Key.StartsWith(o.BuildingId+"Supply",StringComparison.Ordinal)) continue;
                s=new Settings();
                s.Set(o,o.Example);
                Install(s,o.Parameter.StartsWith("灌溉",StringComparison.Ordinal)?water:dirt);
                inputs++;
            }
            Require(inputs==13,"plant catalog");
            s=new Settings();
            s.Set("ColdWheatKeepCropCost",1);
            Install(s);
            s.Set("ColdWheatCycles",90);
            hooks=Install(s,water,dirt);
            var plant=new GameObject();
            plant.Id("ColdWheat");
            plant.components[typeof(Crop)]=new Crop{cropVal=new Crop.CropVal{cropDuration=5400f}};
            var rate=new[]{new ConsumeInfo{tag=new Tag{Name="Water"},massConsumptionRate=20f/600f}};
            var edited=(ConsumeInfo[])hooks.Run(water,plant,rate)[1];
            Require(edited[0].massConsumptionRate==40f/600f && rate[0].massConsumptionRate==20f/600f,"linked inputs");
            s.Set("ColdWheatSupplyDirt",25);
            Install(s,water);
            Install(new Settings());
        }
    }
'@
Add-Type -TypeDefinition ($fixture+"`n"+($parts -join "`n")+"`n}")
[OptInRules.Verification]::Run()
'PASS empty and inactive DLC, selected vent pressure and labels, scoped cargo limits, 13 single inputs and linked crop costs'
