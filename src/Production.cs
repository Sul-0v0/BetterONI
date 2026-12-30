using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Register once per enabled prefab, regardless of the number of edited fields.
    // No recipe, generator or heat patch runs inside a simulation tick.
    internal static class Production {
        static Settings settings;
        static readonly Dictionary<MethodBase,List<Option>> hooks = new Dictionary<MethodBase,List<Option>>();

        internal static void Install(Harmony harmony, Settings s) {
            settings=s;
            hooks.Clear();
            if(s.Get("StationInventory")==1)
                Entry.Attempt("station inventory",delegate { ProductionInventory.Install(harmony); });
            if(s.Get("StationOrders")==1 || s.Get("FarmStationSeconds")>0 || s.Get("PowerControlStationSeconds")>0)
                Entry.Attempt("station orders",delegate { ProductionStations.Install(harmony,s); });
            if(s.Get("NoDreamGas")==1 || s.Get("DreamGasType")>0 || s.Get("DreamGasRateG")>0 ||
               s.Get("DreamJournalsPerCycle")>0)
                Entry.Attempt("dream inputs",delegate { ProductionDream.Install(harmony,s); });

            foreach(Option option in Option.All) {
                if(option.BuildingId==null || s.Get(option)==option.Off) continue;
                string id=option.BuildingId;
                bool heat=option.Key==id+"HeatRateW";
                if(!heat && option.Key!=id+"FuelRateG" && !FlowKey(option,true) && !FlowKey(option,false)) continue;
                try {
                    var owner=typeof(IBuildingConfig).Assembly.GetType(id+"Config",true);
                    var original=heat
                        ? AccessTools.DeclaredMethod(owner,"CreateBuildingDef",Type.EmptyTypes)
                        : AccessTools.DeclaredMethod(owner,"DoPostConfigureComplete",new[]{typeof(GameObject)});
                    if(original==null || original.IsStatic || original.IsAbstract ||
                       original.ReturnType!=(heat?typeof(BuildingDef):typeof(void)))
                        throw new MissingMethodException(owner.Name);
                    List<Option> list;
                    if(!hooks.TryGetValue(original,out list)) {
                        harmony.Patch(original,postfix:new HarmonyMethod(typeof(Production),heat?"OnDef":"OnComplete")
                            { priority=Priority.Last });
                        hooks.Add(original,list=new List<Option>());
                    }
                    list.Add(option);
                } catch(Exception e) { Skip(option,e.Message); }
            }
        }
        static bool FlowKey(Option o,bool input) {
            string prefix=o.BuildingId+(input?"In":"Out");
            return o.Key.Length>prefix.Length+1 && o.Key.StartsWith(prefix,StringComparison.Ordinal)
                && o.Key.EndsWith("G",StringComparison.Ordinal);
        }
        static void Skip(Option o,string why="modified or unexpected prefab") {
            Debug.LogWarning("[OxygenOptional] Skipped "+o.Key+" ("+why+").");
        }
        static void OnDef(MethodBase __originalMethod,BuildingDef __result) {
            foreach(var o in hooks[__originalMethod]) {
                try {
                    if(__result==null || __result.PrefabID!=o.BuildingId) { Skip(o); continue; }
                    float direct=__result.SelfHeatKilowattsWhenActive, exhaust=__result.ExhaustKilowattsWhenActive;
                    if(!ProductionMath.RescaleHeat(ref direct,ref exhaust,o.Stock,settings.Get(o))) {
                        Skip(o); continue;
                    }
                    __result.SelfHeatKilowattsWhenActive=direct;
                    __result.ExhaustKilowattsWhenActive=exhaust;
                } catch(Exception e) { Skip(o,e.Message); }
            }
        }
        static void OnComplete(MethodBase __originalMethod,GameObject __0) {
            foreach(var o in hooks[__originalMethod]) {
                try {
                    var prefab=__0==null?null:__0.GetComponent<KPrefabID>();
                    if(prefab==null || prefab.PrefabTag.Name!=o.BuildingId) { Skip(o); continue; }
                    float rate=settings.Get(o)/1000f;
                    if(o.Key==o.BuildingId+"FuelRateG" ? !Fuel(__0,o,rate) : !Flow(__0,o,rate)) Skip(o);
                } catch(Exception e) { Skip(o,e.Message); }
            }
        }
        static bool Fuel(GameObject go,Option o,float rate) {
            var generators=go.GetComponents<EnergyGenerator>();
            if(generators.Length!=1) return false;
            var generator=generators[0];
            var formula=generator.formula;
            if(formula.inputs==null || formula.inputs.Length!=1 ||
               !ProductionMath.StockRate(formula.inputs[0].consumptionRate,o.Stock)) return false;
            string tag;
            switch(o.BuildingId) {
                case "Generator": tag="Carbon"; break;
                case "HydrogenGenerator": tag="Hydrogen"; break;
                case "WoodGasGenerator": tag="BuildingWood"; break;
                case "MethaneGenerator": tag=GameTags.Methane.Name; break;
                case "PetroleumGenerator": tag=GameTags.CombustibleLiquid.Name; break;
                default: return false;
            }
            if(formula.inputs[0].tag.Name!=tag || formula.inputs[0].maxStoredMass<rate) return false;
            formula.inputs=(EnergyGenerator.InputItem[])formula.inputs.Clone();
            formula.inputs[0].consumptionRate=rate;
            generator.formula=formula;
            return true;
        }
        static bool Flow(GameObject go,Option o,float rate) {
            var components=go.GetComponents<ElementConverter>();
            if(components.Length!=1) return false;
            var converter=components[0];
            bool input=FlowKey(o,true);
            int start=o.BuildingId.Length+(input?2:3);
            string name=o.Key.Substring(start,o.Key.Length-start-1);
            int index=-1;
            if(input) {
                var items=converter.consumedElements;
                if(items==null) return false;
                for(int i=0;i<items.Length;i++) if(items[i].Tag.Name==name) {
                    if(index!=-1 || !ProductionMath.StockRate(items[i].MassConsumptionRate,o.Stock)) return false;
                    index=i;
                }
                if(index<0) return false;
                var copy=(ElementConverter.ConsumedElement[])items.Clone();
                copy[index].MassConsumptionRate=rate;
                if(o.BuildingId=="Electrolyzer") {
                    // A 2 kg buffer and 1 kg/s inlet would starve a faster machine.
                    var storage=go.GetComponent<Storage>();
                    var port=go.GetComponent<ConduitConsumer>();
                    if(port==null || storage==null || storage.capacityKg!=2f ||
                       port.capacityTag!=items[index].Tag || port.consumptionRate!=1f) return false;
                    storage.capacityKg=Math.Max(2f,rate*2f);
                    port.consumptionRate=Math.Max(1f,rate);
                }
                converter.consumedElements=copy;
            } else {
                var items=converter.outputElements;
                if(items==null) return false;
                for(int i=0;i<items.Length;i++) if(items[i].elementHash.ToString()==name) {
                    if(index!=-1 || !ProductionMath.StockRate(items[i].massGenerationRate,o.Stock)) return false;
                    index=i;
                }
                if(index<0) return false;
                var copy=(ElementConverter.OutputElement[])items.Clone();
                copy[index].massGenerationRate=rate;
                converter.outputElements=copy;
            }
            return true;
        }
    }
}
