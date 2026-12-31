using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Configuration is applied when prefabs are built. The logic gates need
    // only the side screen's upper bound, never a simulation tick patch.
    internal static class RulePower {
        static Settings settings;
        static readonly string[] generators={"Generator","WoodGasGenerator","MethaneGenerator","PetroleumGenerator"};

        internal static void Install(Harmony harmony,Settings s) {
            settings=s;
            if(s.Get("PowerTransformerSmallOutputW")>0)
                Attach(harmony,"PowerTransformerSmallConfig","CreateBuildingDef","Transformer",typeof(BuildingDef));
            if(s.Get("PowerTransformerOutputW")>0)
                Attach(harmony,"PowerTransformerConfig","CreateBuildingDef","Transformer",typeof(BuildingDef));
            if(s.Get("MassiveHeatSinkHydrogenG")>0)
                Attach(harmony,"MassiveHeatSinkConfig","DoPostConfigureComplete","Hydrogen",typeof(void),typeof(GameObject));
            if(s.Get("LogicGateFilterMaxSeconds")>0)
                Attach(harmony,"LogicGateFilter","GetSliderMax","FilterMax",typeof(float),typeof(int));
            if(s.Get("LogicGateBufferMaxSeconds")>0)
                Attach(harmony,"LogicGateBuffer","GetSliderMax","BufferMax",typeof(float),typeof(int));
            foreach(string id in generators) {
                if(s.Get(id+"CarbonDioxideG")>0 || (HasWater(id) && s.Get(id+"DirtyWaterG")>0) ||
                   (s.Get(id+"LinkOutputs")==1 && s.Get(id+"FuelRateG")>0))
                    Attach(harmony,id+"Config","DoPostConfigureComplete","Byproducts",typeof(void),typeof(GameObject));
            }
        }
        static void Attach(Harmony h,string owner,string method,string hook,Type result,params Type[] args) {
            Entry.Attempt(owner+"."+hook,delegate {
                var t=typeof(BuildingDef).Assembly.GetType(owner,true);
                var target=AccessTools.DeclaredMethod(t,method,args);
                if(target==null || target.IsStatic || target.IsAbstract || target.ReturnType!=result)
                    throw new MissingMethodException(owner,method);
                h.Patch(target,postfix:new HarmonyMethod(typeof(RulePower),hook){priority=Priority.Last});
            });
        }
        static void Skip(string id) {
            Debug.LogWarning("[OxygenOptional] Skipped "+id+" (modified or unexpected game data).");
        }
        static void FilterMax(ref float __result) {
            if(__result==200f) __result=settings.Get("LogicGateFilterMaxSeconds");
        }
        static void BufferMax(ref float __result) {
            if(__result==200f) __result=settings.Get("LogicGateBufferMaxSeconds");
        }
        static string ConfigId(MethodBase method) {
            string name=method.DeclaringType.Name;
            return name.Substring(0,name.Length-"Config".Length);
        }
        static void Transformer(MethodBase __originalMethod,BuildingDef __result) {
            string id=ConfigId(__originalMethod);
            var o=Option.ByKey(id+"OutputW");
            if(__result==null || __result.PrefabID!=id || __result.GeneratorWattageRating!=o.Stock ||
               __result.GeneratorBaseCapacity!=o.Stock) { Skip(o.Key); return; }
            // Both vanilla ConfigureBuildingTemplate methods subsequently
            // set Battery.capacity and chargeWattage from GeneratorWattageRating.
            __result.GeneratorBaseCapacity=__result.GeneratorWattageRating=settings.Get(o);
        }
        static void Hydrogen(GameObject __0) {
            const string key="MassiveHeatSinkHydrogenG";
            var id=__0==null?null:__0.GetComponent<KPrefabID>();
            if(id==null || id.PrefabTag.Name!="MassiveHeatSink") { Skip(key); return; }
            var converters=__0.GetComponents<ElementConverter>();
            var port=__0.GetComponent<ConduitConsumer>();
            var storage=__0.GetComponent<Storage>();
            var inputs=converters.Length==1?converters[0].consumedElements:null;
            float kg=settings.Get(key)/1000f;
            if(inputs==null || inputs.Length!=1 || inputs[0].Tag.Name!="Hydrogen" ||
               !ProductionMath.StockRate(inputs[0].MassConsumptionRate,10) ||
               port==null || port.capacityTag!=inputs[0].Tag || port.conduitType!=ConduitType.Gas ||
               port.consumptionRate<kg || port.capacityKG<kg || storage==null || storage.capacityKg<kg) {
                Skip(key);
                return;
            }
            var copy=(ElementConverter.ConsumedElement[])inputs.Clone();
            copy[0].MassConsumptionRate=kg;
            converters[0].consumedElements=copy;
        }
        static bool HasWater(string id) { return id=="MethaneGenerator" || id=="PetroleumGenerator"; }
        static bool Linked(Option o,Settings s) {
            return s.Get(o)==o.Off && s.Get(o.BuildingId+"LinkOutputs")==1;
        }
        // The displayed value and the actual formula use the same ratio. A
        // linked unedited rate may fall between two manual 0.01 g/s steps.
        internal static decimal Grams(Option o,Settings s) {
            decimal grams=(decimal)s.GetOrStock(o)/o.Scale;
            if(!Linked(o,s)) return grams;
            var fuel=Option.ByKey(o.BuildingId+"FuelRateG");
            return grams*s.GetOrStock(fuel)/fuel.Stock;
        }
        static void Byproducts(MethodBase __originalMethod,GameObject __0) {
            string id=ConfigId(__originalMethod);
            var prefab=__0==null?null:__0.GetComponent<KPrefabID>();
            if(prefab==null || prefab.PrefabTag.Name!=id) { Skip(id); return; }
            var engines=__0.GetComponents<EnergyGenerator>();
            if(engines.Length!=1) { Skip(id); return; }
            var formula=engines[0].formula;
            if(formula.outputs==null || formula.outputs.Length!=(HasWater(id)?2:1)) { Skip(id); return; }
            // Never change a shared formula in place. Validate all selected
            // rates first, preserving original ports, temperature and offsets.
            var copy=(EnergyGenerator.OutputItem[])formula.outputs.Clone();
            var fuel=Option.ByKey(id+"FuelRateG");
            bool expectedFuel=formula.inputs!=null && formula.inputs.Length==1 &&
                ProductionMath.StockRate(formula.inputs[0].consumptionRate,settings.GetOrStock(fuel));
            if(!Apply(copy,id,SimHashes.CarbonDioxide,expectedFuel) ||
               (HasWater(id) && !Apply(copy,id,SimHashes.DirtyWater,expectedFuel))) {
                Skip(id+" byproducts");
                return;
            }
            formula.outputs=copy;
            engines[0].formula=formula;
        }
        static bool Apply(EnergyGenerator.OutputItem[] copy,string id,SimHashes element,bool expectedFuel) {
            var o=Option.ByKey(id+element+"G");
            if(settings.Get(o)==o.Off) {
                if(!Linked(o,settings)) return true;
                if(!expectedFuel) return false;
            }
            int match=-1;
            for(int i=0;i<copy.Length;i++) if(copy[i].element==element) {
                if(match!=-1 || !(Math.Abs(copy[i].creationRate-o.Stock/(o.Scale*1000f))<0.0000005f)) return false;
                match=i;
            }
            if(match<0) return false;
            copy[match].creationRate=(float)(Grams(o,settings)/1000m);
            return true;
        }
        static int Number(Settings draft,string key) { return draft.GetOrStock(Option.ByKey(key)); }
        static string Display(decimal n) { return n.ToString("0.####",CultureInfo.InvariantCulture); }
        internal static string Hint(Option o,Settings draft) {
            bool en=MenuText.English;
            switch(o.Key) {
                case "PowerTransformerSmallOutputW":
                case "PowerTransformerOutputW":
                    return (en?"Wire limits ":"普通、导线、绝缘、高负荷两档 ")+
                        Number(draft,"BasicWireKW")+" / "+Number(draft,"ConductiveWireKW")+" / "+
                        Number(draft,"InsulatedWireKW")+" / "+Number(draft,"HeavyWireKW")+" / "+
                        Number(draft,"WireKW")+" kW"+(draft.GetOrStock(o)>1000*Number(draft,"BasicWireKW")?
                        (en?" · Full load exceeds basic wire rating":"，满载超普通电线额定值"):"");
                case "MassiveHeatSinkHydrogenG":
                    string cooling=Display(Math.Round(1000m*Number(draft,"CoolingKDTU")/draft.GetOrStock(o),2));
                    return en?"Per kg of Hydrogen, "+cooling+" kDTU at full load":
                        "满负荷每千克氢气可移除约 "+cooling+" kDTU 热量，缺氢仍停机";
            }
            string id=o.BuildingId;
            if(Array.IndexOf(generators,id)<0) return null;
            if(o.Key==id+"CarbonDioxideG" || o.Key==id+"DirtyWaterG") {
                if(!Linked(o,draft)) return null;
                return (en?"Linked to fuel, est. ":"随燃料用量，预计排放 ")+Display(Grams(o,draft))+
                    (en?" g/s. A manual value takes priority.":" g/s，单独指定优先");
            }
            if(o.Key!=id+"FuelRateG") return null;
            string co2=Display(Grams(Option.ByKey(id+"CarbonDioxideG"),draft));
            string water=HasWater(id)?(en?", polluted water ":"，污染水 ")+Display(Grams(Option.ByKey(id+"DirtyWaterG"),draft))+" g/s":"";
            return (en?"Est. Carbon Dioxide ":"预计二氧化碳 ")+co2+" g/s"+water;
        }
    }
}
