using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // One pass after the adult and juvenile prefabs have been built. The
    // feeders and DietManager collect their own diet tables after this point.
    internal static class RanchDiet {
        sealed class Change {
            internal readonly Option Option;
            internal readonly float Factor;
            internal Change(Option option,float factor) { Option=option; Factor=factor; }

            internal bool Matches(Diet.Info info) {
                if(Option.FoodOutput!=null && info.producedElement.Name!=Option.FoodOutput) return false;
                if(Option.IsConversion && (!info.producedElement.IsValid || info.producedConversionRate<=0f)) return false;
                string tag=Option.FoodTag;
                if(tag=="*") return true;
                bool except=tag[0]=='!';
                return info.consumedTags.Contains(new Tag(except?tag.Substring(1):tag))!=except;
            }
        }

        sealed class Plan {
            internal readonly List<Change> Changes=new List<Change>();
            internal Diet Applied;
        }
        static readonly Dictionary<string,Plan> plans=new Dictionary<string,Plan>(StringComparer.Ordinal);

        internal static void Install(Harmony h,Settings s) {
            plans.Clear();
            foreach(var o in Option.All) {
                if(string.IsNullOrEmpty(o.FoodTag) || s.Get(o)==o.Off || o.Stock<=0) continue;
                float factor=s.GetOrStock(o)/(float)o.Stock;
                if(factor<=0f || factor==1f) continue;
                Plan plan;
                if(!plans.TryGetValue(o.BuildingId,out plan)) plans.Add(o.BuildingId,plan=new Plan());
                plan.Changes.Add(new Change(o,factor));
            }
            if(plans.Count==0) return;
            var target=AccessTools.DeclaredMethod(typeof(EntityConfigManager),"LoadGeneratedEntities",new[]{typeof(List<Type>)});
            if(target==null) throw new MissingMethodException("EntityConfigManager.LoadGeneratedEntities");
            h.Patch(target,postfix:new HarmonyMethod(typeof(RanchDiet),"Apply"){priority=Priority.Last});
        }

        static void Apply() {
            foreach(var pair in plans) {
                try {
                    var prefab=Assets.TryGetPrefab(new Tag(pair.Key));
                    if(prefab==null || prefab.GetDef<BabyMonitor.Def>()!=null) continue;
                    Adjust(pair.Key,pair.Value,prefab.GetDef<CreatureCalorieMonitor.Def>(),
                        prefab.GetDef<SolidConsumerMonitor.Def>(),prefab.GetDef<GasAndLiquidConsumerMonitor.Def>(),
                        prefab.GetDef<BeehiveCalorieMonitor.Def>());
                } catch(Exception e) {
                    Debug.LogWarning("[OxygenOptional] Skipped diet for "+pair.Key+": "+e.Message);
                }
            }
        }

        // These are the vanilla formulas for the minimum excretion batch.
        // Fixed calorie thresholds and timed excretions need no adjustment.
        static float BatchFactor(string id,float intake,float conversion) {
            switch(id) {
                // Minimum mass of product, including grazing by plant growth.
                case "Chameleon": case "Drecko": case "DreckoPlastic": case "Moo": case "DieselMoo":
                    return 1f/(intake*conversion);
                // Minimum consumed mass, expressed in calories of the reference food.
                case "HatchHard": case "HatchMetal": case "HatchVeggie":
                case "Crab": case "CrabFreshWater": case "CrabWood":
                case "DivergentBeetle": case "DivergentWorm":
                case "IceBelly": case "GoldBelly": case "AlgaeStego": case "Stego":
                case "Oilfloater": case "OilfloaterHighTemp": case "OilfloaterDecor":
                case "Puft": case "PuftAlpha": case "PuftBleachstone": case "PuftOxylite":
                case "Pacu": case "PacuCleaner": case "PacuTropical": case "PrehistoricPacu":
                case "ParrotFish": case "Raptor": case "SeaHorse": case "Snail": case "SnailIron":
                    return 1f/intake;
                default: return 1f;
            }
        }

        static void Adjust(string id,Plan plan,CreatureCalorieMonitor.Def calories,SolidConsumerMonitor.Def solid,
                GasAndLiquidConsumerMonitor.Def gas,BeehiveCalorieMonitor.Def hive) {
            var source=calories!=null?calories.diet:hive!=null?hive.diet:null;
            if(source==null || source==plan.Applied || source.infos==null || source.infos.Length==0) return;
            var items=new Diet.Info[source.infos.Length];
            bool changed=false;
            float batch=1f,inhale=1f;
            for(int i=0;i<items.Length;i++) {
                var food=source.infos[i];
                float intake=1f,conversion=1f;
                foreach(var change in plan.Changes) {
                    if(!change.Matches(food)) continue;
                    if(change.Option.IsConversion) conversion=change.Factor;
                    else intake=change.Factor;
                }
                // The worm uses sulfur to size its batch, even when eating
                // sucrose. Stone hatches size theirs from the rock entry.
                bool reference=id=="DivergentWorm"?food.consumedTags.Contains(new Tag("Sulfur")):
                    id=="HatchHard"?food.consumedTags.Contains(new Tag("Basalt")):i==0;
                if(reference) batch=BatchFactor(id,intake,conversion);
                if(i==0) inhale=intake;
                else if(intake!=inhale) inhale=1f;
                // Keep all tags, disease data, hunting/grazing modes, solid
                // tile flags and bite animations private to this adult's diet.
                var copy=items[i]=new Diet.Info(food);
                if(intake!=1f) {
                    typeof(Diet.Info).GetProperty("caloriesPerKg").SetValue(copy,food.caloriesPerKg/intake,null);
                    changed=true;
                }
                if(conversion!=1f) {
                    typeof(Diet.Info).GetProperty("producedConversionRate").SetValue(copy,food.producedConversionRate*conversion,null);
                    changed=true;
                }
            }
            if(!changed) return;
            // Rebuild consumedTagToInfo, direct plant, solid and prey indexes
            // together. A storage-only gas/liquid monitor has no matching diet.
            var replacement=new Diet(items);
            if(calories!=null) {
                calories.diet=replacement;
                calories.minConsumedCaloriesBeforePooping*=batch;
            } else hive.diet=replacement;
            if(solid!=null && solid.diet==source) solid.diet=replacement;
            if(gas!=null && gas.diet==source) {
                gas.diet=replacement;
                gas.consumptionRate*=inhale;
            }
            plan.Applied=replacement;
        }
    }
}
