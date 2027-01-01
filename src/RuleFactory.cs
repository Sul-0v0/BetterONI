using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Continuous conversion and per-batch fabrication have different clocks.
    // Update the original definitions once, not a building's live work queue.
    internal static class RuleFactory {
        static Settings settings;
        const string TimeSuffix="RecipeTimePercent";
        static readonly Dictionary<string,int> times=new Dictionary<string,int>(StringComparer.Ordinal);
        static readonly ConditionalWeakTable<ComplexRecipe,object> applied=new ConditionalWeakTable<ComplexRecipe,object>();
        static readonly string[] waterNames={"SaltWater","Brine","MurkyBrine"};
        static readonly string[] waterKeys={"DesalinatorSaltWaterPercent","DesalinatorBrinePercent","DesalinatorMurkyBrinePercent"};
        static readonly float[] freshRates={4.65f,3.5f,3.5f};
        static readonly float[] saltRates={.35f,1.5f,1.5f};

        internal static void Install(Harmony harmony,Settings s) {
            settings=s;
            if(s.Get("AirFilterThroughputPercent")!=0 || s.Get("AirFilterMediumKg")!=0 ||
               s.Get("AirFilterOxygenKg")!=0 || s.Get("AirFilterClayKg")!=0)
                Attach(harmony,typeof(AirFilterConfig),"AirFilter","AfterFilter");
            if(s.Get("PolymerizerFeedKg")!=0 || s.Get("PolymerizerSteamKg")!=0 || s.Get("PolymerizerCO2Kg")!=0)
                Attach(harmony,typeof(PolymerizerConfig),"Polymerizer","AfterPress");
            foreach(string key in waterKeys) if(s.Get(key)!=0) {
                Attach(harmony,typeof(DesalinatorConfig),"Desalinator","AfterDesalinator");
                break;
            }
            times.Clear();
            foreach(Option o in Option.All)
                if(o.BuildingId!=null && o.Key.EndsWith(TimeSuffix,StringComparison.Ordinal) && s.Get(o)!=o.Off)
                    times[o.BuildingId]=s.Get(o);
            if(times.Count!=0) Entry.Attempt("recipe times",delegate {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ComplexRecipeManager),"PostProcess",Type.EmptyTypes),
                    postfix:new HarmonyMethod(typeof(RuleFactory),"AfterRecipes"){priority=Priority.Last});
            });
        }
        static void Attach(Harmony harmony,Type owner,string name,string hook) {
            Entry.Attempt(name,delegate {
                harmony.Patch(AccessTools.DeclaredMethod(owner,"DoPostConfigureComplete",new[]{typeof(GameObject)}),
                    postfix:new HarmonyMethod(typeof(RuleFactory),hook){priority=Priority.Last});
            });
        }
        static bool IsTarget(GameObject go,string id) {
            var prefab=go==null?null:go.GetComponent<KPrefabID>();
            return prefab!=null && prefab.PrefabTag.Name==id;
        }
        static void Skip(string name) {
            Debug.LogWarning("[OxygenOptional] Skipped "+name+" (modified or unexpected conversion).");
        }

        // ElementConverter's entries are value types. Preserve their tags, temperatures,
        // storage flags and ordering. Commit the set only after stock-rate checks pass.
        sealed class Conversion {
            readonly ElementConverter source;
            ElementConverter.ConsumedElement[] inputs;
            ElementConverter.OutputElement[] outputs;
            internal Conversion(ElementConverter converter) {
                source=converter;
            }
            internal bool Input(string tag,float stock,float rate) {
                var entries=source.consumedElements;
                if(entries==null) return false;
                int index=-1;
                for(int i=0;i<entries.Length;i++) if(entries[i].Tag.Name==tag) {
                    if(index>=0 || !Near(entries[i].MassConsumptionRate,stock)) return false;
                    index=i;
                }
                if(index<0) return false;
                if(entries[index].MassConsumptionRate==rate) return true;
                if(inputs==null) inputs=(ElementConverter.ConsumedElement[])entries.Clone();
                inputs[index].MassConsumptionRate=rate;
                return true;
            }
            internal bool Output(SimHashes hash,float stock,float rate) {
                var entries=source.outputElements;
                if(entries==null) return false;
                int index=-1;
                for(int i=0;i<entries.Length;i++) if(entries[i].elementHash==hash) {
                    if(index>=0 || !Near(entries[i].massGenerationRate,stock)) return false;
                    index=i;
                }
                if(index<0) return false;
                if(entries[index].massGenerationRate==rate) return true;
                if(outputs==null) outputs=(ElementConverter.OutputElement[])entries.Clone();
                outputs[index].massGenerationRate=rate;
                return true;
            }
            internal void Commit() {
                if(inputs!=null) source.consumedElements=inputs;
                if(outputs!=null) source.outputElements=outputs;
            }
        }
        static bool Near(float value,float stock) { return Math.Abs(value-stock)<.000001f; }
        static bool Shape(ElementConverter c,int inputs,int outputs) {
            return c!=null && c.consumedElements!=null && c.consumedElements.Length==inputs &&
                c.outputElements!=null && c.outputElements.Length==outputs;
        }
        static int Value(Settings s,string key) { return s.GetOrStock(Option.ByKey(key)); }

        // The vanilla intake can collect 500 g/s. Even at 200%, conversion needs
        // only 200 g/s. Leave intake, manual delivery and the 10 kg dropper intact.
        static void AfterFilter(GameObject __0) {
            try { if(!Filter(__0)) Skip("AirFilter"); }
            catch(Exception e) { Skip("AirFilter "+e.Message); }
        }
        static bool Filter(GameObject go) {
            if(!IsTarget(go,"AirFilter")) return false;
            var all=go.GetComponents<ElementConverter>();
            if(all.Length!=1 || all[0]==null) return false;
            // Only throughput owns the whole recipe. A base-rate edit may coexist
            // with another mod's independent changes to the other ingredients.
            bool linked=settings.Get("AirFilterThroughputPercent")!=0;
            if(linked && !Shape(all[0],2,2)) return false;
            var edit=new Conversion(all[0]);
            float scale=Value(settings,"AirFilterThroughputPercent")/100f;
            // The three per-cycle settings are in tenths of a kg, not rounded g/s.
            if(linked && !edit.Input("ContaminatedOxygen",.1f,.1f*scale)) return false;
            if((linked || settings.Get("AirFilterMediumKg")!=0) &&
               !edit.Input("Filter",80f/600f,Value(settings,"AirFilterMediumKg")/6000f*scale)) return false;
            if((linked || settings.Get("AirFilterOxygenKg")!=0) &&
               !edit.Output(SimHashes.Oxygen,54f/600f,Value(settings,"AirFilterOxygenKg")/6000f*scale)) return false;
            if((linked || settings.Get("AirFilterClayKg")!=0) &&
               !edit.Output(SimHashes.Clay,86f/600f,Value(settings,"AirFilterClayKg")/6000f*scale)) return false;
            edit.Commit();
            return true;
        }
        static void AfterPress(GameObject __0) {
            try { if(!Press(__0)) Skip("Polymerizer"); }
            catch(Exception e) { Skip("Polymerizer "+e.Message); }
        }
        static bool Press(GameObject go) {
            if(!IsTarget(go,"Polymerizer")) return false;
            var all=go.GetComponents<ElementConverter>();
            if(all.Length!=1 || !Shape(all[0],1,3) || !all[0].inputIsCategory) return false;
            var edit=new Conversion(all[0]);
            int feed=settings.Get("PolymerizerFeedKg"), steam=settings.Get("PolymerizerSteamKg"),
                gas=settings.Get("PolymerizerCO2Kg");
            ConduitConsumer port=null;
            if(feed!=0) {
                var ports=go.GetComponents<ConduitConsumer>();
                if(ports.Length!=1) return false;
                port=ports[0];
                if(port.capacityTag!=GameTags.PlastifiableLiquid || !Near(port.consumptionRate,1000f/600f) ||
                   !Near(port.capacityKG,1000f/600f) ||
                   !edit.Input(GameTags.PlastifiableLiquid.Name,500f/600f,feed/600f)) return false;
            }
            // The existing plastic output setting is applied by Production.
            if(steam!=0 && !edit.Output(SimHashes.Steam,5f/600f,steam/6000f)) return false;
            if(gas!=0 && !edit.Output(SimHashes.CarbonDioxide,5f/600f,gas/6000f)) return false;
            if(port!=null && feed>500) {
                port.capacityKG=feed/300f;
                port.consumptionRate=feed/300f;
            }
            edit.Commit();
            return true;
        }
        static void AfterDesalinator(GameObject __0) {
            try {
                if(!IsTarget(__0,"Desalinator")) {Skip("Desalinator"); return;}
                var all=__0.GetComponents<ElementConverter>();
                for(int i=0;i<waterKeys.Length;i++) {
                    int percent=settings.Get(waterKeys[i]);
                    if(percent!=0 && !Water(all,i,percent)) Skip(waterKeys[i]);
                }
            } catch(Exception e) { Skip("Desalinator "+e.Message); }
        }
        static bool Water(ElementConverter[] all,int kind,int percent) {
            ElementConverter match=null;
            foreach(var c in all) {
                if(c.consumedElements==null) continue;
                foreach(var input in c.consumedElements) if(input.Tag.Name==waterNames[kind]) {
                    if(match!=null || !Shape(c,1,2)) return false;
                    match=c;
                }
            }
            if(match==null) return false;
            var edit=new Conversion(match);
            float factor=percent/100f;
            if(!edit.Input(waterNames[kind],5f,5f*factor) ||
               !edit.Output(kind==2?SimHashes.DirtyWater:SimHashes.Water,freshRates[kind],freshRates[kind]*factor) ||
               !edit.Output(SimHashes.Salt,saltRates[kind],saltRates[kind]*factor)) return false;
            edit.Commit();
            return true;
        }

        // PostProcess expands ingredient variants. Only touch final, single-owner
        // recipes, once per object, retaining per-recipe differences and skill bonuses.
        static void AfterRecipes(ComplexRecipeManager __instance) {
            try {
                if(__instance.recipes==null) return;
                foreach(var recipe in __instance.recipes) {
                    if(recipe==null || recipe.fabricators==null || recipe.fabricators.Count!=1 ||
                       !(recipe.time>0f) || float.IsInfinity(recipe.time)) continue;
                    int percent;
                    object prior;
                    string owner=recipe.fabricators[0].Name;
                    if(owner==null || !times.TryGetValue(owner,out percent) || applied.TryGetValue(recipe,out prior)) continue;
                    float next=recipe.time*(percent/100f);
                    if(next>0f && !float.IsInfinity(next)) {
                        applied.Add(recipe,recipe.fabricators);
                        recipe.time=next;
                    }
                }
            } catch(Exception e) { Debug.LogWarning("[OxygenOptional] Recipe times: "+e); }
        }
        static string Number(decimal n) { return n.ToString("0.####",CultureInfo.InvariantCulture); }
        internal static string Hint(Option o,Settings s) {
            bool en=MenuText.English;
            if(o.BuildingId=="AirFilter") {
                if(o.Key=="AirFilterThroughputPercent")
                    return (en?"Polluted oxygen ":"污染氧 ") + Value(s,o.Key) +
                        (en?" g/s. Scales all three base rates.":" g/s，以下三项基准量同步乘此倍率");
                if(o.Key=="AirFilterMediumKg" || o.Key=="AirFilterOxygenKg" || o.Key=="AirFilterClayKg") {
                    decimal actual=Value(s,o.Key)*Value(s,"AirFilterThroughputPercent")/1000m;
                    return (en?"At this rate, ":"按当前处理量，预计 ")+Number(actual)+
                        (en?" kg/cycle":" kg/周期")+"  ≈ "+Number(Math.Round(actual/0.6m,2))+" g/s";
                }
            }
            if(o.BuildingId=="Desalinator") for(int i=0;i<waterKeys.Length;i++) if(o.Key==waterKeys[i]) {
                decimal scale=Value(s,o.Key)/100m;
                string water=i==2?(en?"polluted water":"污染水"):(en?"water":"水");
                return (en?"Per second, ":"每秒 ")+Number(5m*scale)+" kg → "+
                    Number((decimal)freshRates[i]*scale)+" kg "+water+" + "+
                    Number((decimal)saltRates[i]*scale)+(en?" kg salt":" kg 盐");
            }
            if(o.BuildingId!=null && o.Key.EndsWith(TimeSuffix,StringComparison.Ordinal)) {
                int seconds=o.BuildingId=="SupermaterialRefinery"?80:40;
                return (en?"For example, ":"例如，原版 ")+seconds+" s → "+Number(seconds*Value(s,o.Key)/100m)+
                    (en?" s before skill bonuses":" s，技能加成另算");
            }
            if(o.Key=="PolymerizerFeedKg" || o.Key=="PolymerizerSteamKg" || o.Key=="PolymerizerCO2Kg") {
                string label=o.Key=="PolymerizerSteamKg"?(en?"Steam released with plastic":"随塑料落料排放蒸汽"):
                    o.Key=="PolymerizerCO2Kg"?(en?"Piped carbon dioxide":"二氧化碳走排气管"):(en?"Plastic Monomer":"塑料单体");
                return label+(en?", avg. ":"，平均 ")+Number(Math.Round(Value(s,o.Key)/(decimal)o.Scale/0.6m,2))+" g/s";
            }
            return null;
        }
    }
}
