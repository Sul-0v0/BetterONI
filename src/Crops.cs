using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class Crops {
        static Dictionary<string,Rule> active;

        internal static void Install(Harmony harmony,Settings settings) {
            active=Rules(settings,DlcManager.IsExpansion1Active());
            if(active.Count==0) return;
            harmony.Patch(Target(),prefix:new HarmonyMethod(typeof(Crops),"BeforePlant"){priority=Priority.Last});
        }

        // Only the CropVal overload builds both the maturity trait and the
        // harvest callback. Find it by its inputs and refuse ambiguous matches.
        internal static MethodInfo Target() {
            MethodInfo target=null;
            foreach(var method in typeof(EntityTemplates).GetMethods(BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly)) {
                if(method.Name!="ExtendEntityToBasicPlant" || method.ReturnType!=typeof(GameObject) || method.IsGenericMethod) continue;
                var args=method.GetParameters();
                if(args.Length<2 || args[0].ParameterType!=typeof(GameObject) || args[1].ParameterType!=typeof(Crop.CropVal)) continue;
                if(target!=null) throw new AmbiguousMatchException(method.Name);
                target=method;
            }
            if(target==null) throw new MissingMethodException("EntityTemplates","ExtendEntityToBasicPlant");
            return target;
        }

        internal static Dictionary<string,Rule> Rules(Settings settings,bool expansion) {
            var rules=new Dictionary<string,Rule>(StringComparer.Ordinal);
            Add(rules,settings,"BasicSingleHarvestPlant","BasicPlantFood");
            Add(rules,settings,"PrickleFlower","PrickleFruit");
            Add(rules,settings,"MushroomPlant","Mushroom");
            Add(rules,settings,"ColdWheat","ColdWheatSeed");
            Add(rules,settings,"SpiceVine","SpiceNut");
            Add(rules,settings,"BasicFabricPlant","BasicFabric");
            Add(rules,settings,"SwampLily","SwampLilyFlower");
            Add(rules,settings,"SeaLettuce","Lettuce");
            Add(rules,settings,"BeanPlant","BeanPlantSeed");
            Add(rules,settings,"SaltPlant","Salt");
            if(expansion) Add(rules,settings,"SwampHarvestPlant","SwampFruit");
            return rules;
        }

        static void Add(Dictionary<string,Rule> rules,Settings settings,string plant,string product) {
            Option growth=Option.ByKey(plant+"Cycles"), harvest=Option.ByKey(plant+"Yield");
            int time=settings.Get(growth), count=settings.Get(harvest);
            if(time==growth.Off && count==harvest.Off) return;
            rules.Add(plant,new Rule(product,growth.Stock,harvest.Stock,time,count));
        }

        static void BeforePlant(GameObject __0,ref Crop.CropVal __1) {
            try {
                var prefab=__0==null ? null : __0.GetComponent<KPrefabID>();
                string id=prefab==null ? null : prefab.PrefabTag.Name;
                Rule rule;
                if(id==null || !active.TryGetValue(id,out rule)) return;
                string skipped;
                __1=rule.Apply(__1,out skipped);
                if(skipped!=null) UnityEngine.Debug.LogWarning("[OxygenOptional] Skipped "+id+" "+skipped+" (unexpected or modified crop data).");
            } catch(Exception e) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Skipped crop override: "+e.Message);
            }
        }

        internal sealed class Rule {
            readonly string product;
            readonly float stockSeconds,stockQuantity,seconds,quantity;
            internal Rule(string product,int stockTime,int stockQuantity,int time,int quantity) {
                this.product=product;
                // UI values are tenths of a 600-second cycle, off is zero.
                stockSeconds=stockTime*60f;
                this.stockQuantity=stockQuantity;
                seconds=time*60f;
                this.quantity=quantity;
            }

            internal Crop.CropVal Apply(Crop.CropVal source,out string skipped) {
                skipped="harvest";
                if(source==null || source.GetType()!=typeof(Crop.CropVal) || !source.renewable ||
                   source.products==null || source.products.Count!=1) return source;
                var item=source.products[0];
                float duration=source.cropDuration;
                if(item.cropId!=product || !(item.quantity>0f) || !(duration>0f) ||
                   float.IsInfinity(item.quantity) || float.IsInfinity(duration)) return source;

                bool changeTime=seconds>0f && duration==stockSeconds;
                bool changeYield=quantity>0f && item.quantity==stockQuantity;
                bool skipTime=seconds>0f && !changeTime, skipYield=quantity>0f && !changeYield;
                skipped=skipTime ? (skipYield ? "duration and yield" : "duration") : (skipYield ? "yield" : null);
                if(!changeTime && !changeYield) return source;

                // ProductInfo is a struct. Copy it and its container, leaving shared
                // HARVEST data intact for other templates and other mods.
                if(changeYield) item.quantity=quantity;
                return new Crop.CropVal(new List<Crop.CropVal.ProductInfo>{item},
                    changeTime ? seconds : duration,source.renewable);
            }
        }
    }
}
