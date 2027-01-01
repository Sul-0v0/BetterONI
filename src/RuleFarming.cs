using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using ConsumeInfo = PlantElementAbsorber.ConsumeInfo;

namespace OxygenOptional {
    internal static class RuleFarming {
        // Plant IDs and element IDs are shared with the option catalog. A matching
        // tag is required even when a plant only has one feed on this game build.
        static bool Supply(Option o) {
            return o.Category==Categories.Farming && o.BuildingId!=null &&
                o.Key.StartsWith(o.BuildingId+"Supply",StringComparison.Ordinal);
        }

        internal struct Demand {
            internal readonly decimal Daily, Total;
            internal readonly int Duration;
            internal readonly bool Linked;
            internal Demand(Option o,Settings draft) {
                Option growth=Option.ByKey(o.BuildingId+"Cycles");
                int cycles=draft.GetOrStock(growth);
                Linked=draft.Get(o.BuildingId+"KeepCropCost")==1 && cycles!=growth.Stock;
                Duration=cycles*60;
                decimal input=(decimal)draft.GetOrStock(o)/o.Scale;
                Total=input*(Linked?growth.Stock:cycles)/10m;
                Daily=Linked?Total*10m/cycles:input;
            }
        }

        static string Number(decimal n) {
            return n.ToString("0.####",CultureInfo.InvariantCulture);
        }
        internal static string Hint(Option o,Settings draft) {
            if(o.Category==Categories.Farming && o.BuildingId!=null && o.Key==o.BuildingId+"Yield") {
                Option growth=Option.ByKey(o.BuildingId+"Cycles");
                string daily=Number(draft.GetOrStock(o)*10m/draft.GetOrStock(growth));
                if(MenuText.English) return MenuText.T(o.Help)+" ~"+daily+"/cycle";
                return o.Help+"，平均约 "+daily+" "+o.Unit+"/周期";
            }
            if(Supply(o)) {
                Demand cost=new Demand(o,draft);
                if(MenuText.English) return Number(cost.Daily)+" kg/cycle · "+Number(cost.Total)+" kg/harvest at base growth";
                return "栽培 "+Number(cost.Daily)+" kg/周期，预计每茬 "+Number(cost.Total)+" kg（无加速）";
            }
            if(o.Key=="HatchCoalPercent") {
                decimal kg=draft.GetOrStock(Option.ByKey("HatchMineralKg"));
                string coal=Number(kg*draft.GetOrStock(o)/100m);
                if(MenuText.English) return "Adult Hatch at full rate · "+kg+" kg minerals → ~"+coal+" kg coal/cycle";
                return "基础代谢下每周期吃 "+kg+" kg 矿物，平均产煤约 "+coal+" kg";
            }
            return null;
        }

        static readonly Dictionary<string,Demand> active=new Dictionary<string,Demand>(StringComparer.Ordinal);
        static Settings settings;
        internal static void Install(Harmony harmony,Settings s) {
            settings=s;
            active.Clear();
            bool irrigated=false,fertilized=false;
            foreach(Option o in Option.All) {
                if(!Supply(o)) continue;
                Demand cost=new Demand(o,s);
                // KeepCropCost can change either input even when its own slider is at stock.
                if(cost.Daily*o.Scale==o.Stock || (o.ExpansionOnly && !DlcManager.IsExpansion1Active())) continue;
                switch(o.Key.Substring(o.BuildingId.Length+"Supply".Length)) {
                    case "Water": case "DirtyWater": case "SaltWater": case "Ethanol":
                        irrigated=true; break;
                    case "Dirt": case "SlimeMold": case "Phosphorite": case "Sand":
                        fertilized=true; break;
                    default: continue;
                }
                active.Add(o.Key,cost);
            }
            if(irrigated) AttachInput(harmony,"ExtendPlantToIrrigated");
            if(fertilized) AttachInput(harmony,"ExtendPlantToFertilizable");
            if(s.Get("HatchMineralKg")>0 || s.Get("HatchCoalPercent")>0) {
                var target=AccessTools.DeclaredMethod(typeof(BaseHatchConfig),"SetupDiet",
                    new[]{typeof(GameObject),typeof(List<Diet.Info>),typeof(float),typeof(float)});
                if(target==null || !target.IsStatic || target.ReturnType!=typeof(GameObject))
                    throw new MissingMethodException("BaseHatchConfig.SetupDiet");
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(RuleFarming),"OnHatch"){priority=Priority.Last});
            }
        }

        static void AttachInput(Harmony harmony,string method) {
            Entry.Attempt("crop inputs "+method,delegate {
                var target=AccessTools.DeclaredMethod(typeof(EntityTemplates),method,
                    new[]{typeof(GameObject),typeof(ConsumeInfo[])});
                if(target==null || !target.IsStatic || target.ReturnType!=typeof(GameObject))
                    throw new MissingMethodException(method);
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(RuleFarming),"OnPlant"){priority=Priority.Last});
            });
        }

        static void OnPlant(GameObject __0,ref ConsumeInfo[] __1) {
            try {
                var prefab=__0==null?null:__0.GetComponent<KPrefabID>();
                if(prefab==null || __1==null || __1.Length!=1) return;
                string key=prefab.PrefabTag.Name+"Supply"+__1[0].tag.Name;
                Demand cost;
                if(!active.TryGetValue(key,out cost)) return;
                Option o=Option.ByKey(key);
                var crop=__0.GetComponent<Crop>();
                if(!(Math.Abs(__1[0].massConsumptionRate*600f-o.Stock/(float)o.Scale)<0.0001f) ||
                   (cost.Linked && (crop==null || crop.cropVal==null || crop.cropVal.cropDuration!=cost.Duration))) {
                    Debug.LogWarning("[OxygenOptional] Skipped "+key+" (modified input or growth time).");
                    return;
                }
                var copy=(ConsumeInfo[])__1.Clone();
                copy[0].massConsumptionRate=(float)(cost.Daily/600m);
                __1=copy;
            } catch(Exception e) {
                Debug.LogWarning("[OxygenOptional] Skipped plant input: "+e.Message);
            }
        }

        // Edit the normal adult's single mineral entry before the game builds
        // its diet lookup tables. Edible foods use their own calorie values.
        static void OnHatch(GameObject __0,ref List<Diet.Info> __1,ref float __2,float __3) {
            try {
                var prefab=__0==null?null:__0.GetComponent<KPrefabID>();
                if(prefab==null || prefab.PrefabTag.Name!=HatchConfig.ID) return;
                if(!ChangeDiet(ref __1,ref __2,__3,settings))
                    Debug.LogWarning("[OxygenOptional] Skipped Hatch mineral diet (modified or unexpected diet).");
            } catch(Exception e) {
                Debug.LogWarning("[OxygenOptional] Skipped Hatch diet: "+e.Message);
            }
        }
        internal static bool ChangeDiet(ref List<Diet.Info> items,ref float reference,float batch,Settings s) {
            if(items==null || batch!=25f || reference!=5000f || HatchTuning.STANDARD_CALORIES_PER_CYCLE!=700000f)
                return false;
            Tag sand=SimHashes.Sand.CreateTag(), dirt=SimHashes.Dirt.CreateTag();
            int index=-1;
            for(int i=0;i<items.Count;i++) {
                if(items[i]==null || items[i].consumedTags==null) return false;
                if(!items[i].consumedTags.Contains(sand)) continue;
                if(index!=-1) return false;
                index=i;
            }
            if(index<0) return false;
            var entry=items[index];
            if(!entry.consumedTags.Contains(dirt) || entry.consumedTags.Count!=9 ||
               entry.producedElement!=SimHashes.Carbon.CreateTag() || entry.caloriesPerKg!=reference ||
               entry.producedConversionRate!=0.5f || entry.foodType!=Diet.Info.FoodType.EatSolid ||
               entry.diseaseIdx!=byte.MaxValue || entry.diseasePerKgProduced!=0f ||
               entry.emmitDiseaseOnCell || entry.produceSolidTile) return false;
            float calories=HatchTuning.STANDARD_CALORIES_PER_CYCLE/s.GetOrStock(Option.ByKey("HatchMineralKg"));
            float coal=s.GetOrStock(Option.ByKey("HatchCoalPercent"))/100f;
            var copy=new List<Diet.Info>(items);
            copy[index]=new Diet.Info(new HashSet<Tag>(entry.consumedTags),entry.producedElement,
                calories,coal,null,0f,false,entry.foodType,false,entry.eatAnims);
            items=copy;
            // SetupDiet derives the 25 kg mineral batch trigger from this rate.
            reference=calories;
            return true;
        }
    }
}
