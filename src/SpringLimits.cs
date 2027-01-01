using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // No mutation of the world generator, saved instance rolls or modifier tables.
    internal static class SpringLimits {
        static readonly Dictionary<string,float> limits=new Dictionary<string,float>(StringComparer.Ordinal);

        internal static bool Available(string key) {
            switch(key) {
                case "GeyserKg_molten_aluminum": case "GeyserKg_molten_cobalt":
                case "GeyserKg_molten_niobium": case "GeyserKg_molten_tungsten":
                case "GeyserKg_liquid_sulfur": return DlcManager.IsExpansion1Active();
                case "GeyserKg_murky_brine": return DlcManager.IsContentSubscribed("DLC5_ID");
                default: return true;
            }
        }
        internal static void Install(Harmony h,Settings s) {
            limits.Clear();
            foreach(var o in Option.All) {
                if(o.Category!=Categories.Springs || !s.Changed(o) || !Available(o.Key)) continue;
                limits[o.Key.Substring(Option.SpringPrefix.Length)]=s.Get(o)/(float)o.Scale;
            }
            if(limits.Count==0) return;
            h.Patch(AccessTools.DeclaredMethod(typeof(GeyserConfigurator.GeyserInstanceConfiguration),"GetMaxPressure"),
                postfix:new HarmonyMethod(typeof(SpringLimits),"Limit"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Geyser),"CollectDescriptors"),
                postfix:new HarmonyMethod(typeof(SpringLimits),"Describe"));
        }
        static void Limit(GeyserConfigurator.GeyserInstanceConfiguration __instance,ref float __result) {
            var kind=__instance.geyserType;
            float requested;
            if(kind==null || kind.id==null || !limits.TryGetValue(kind.id,out requested)) return;
            // Replace only the base contribution, keeping other mods' additive offsets.
            float slope=Geyser.maxPressureModificationMethod==Geyser.ModificationMethod.Percentages?
                1f+__instance.GetModifier().maxPressureModifier:1f;
            float result=__result+(requested-kind.maxPressure)*slope;
            if(result>0f && !float.IsInfinity(result)) __result=result;
        }
        static void Describe(Geyser __instance,List<Descriptor> __1) {
            if(__instance==null || __1==null || __instance.configuration==null) return;
            var kind=__instance.configuration.geyserType;
            if(kind==null || kind.id==null || !limits.ContainsKey(kind.id)) return;
            var study=__instance.GetComponent<Studyable>();
            if(study==null || !study.Studied) return;
            var emitter=__instance.GetComponent<ElementEmitter>();
            if(emitter==null || !(emitter.maxPressure>0f)) return;
            string value=emitter.maxPressure.ToString("0.####",CultureInfo.InvariantCulture);
            __1.Add(new Descriptor("超压阈值：<b>"+value+" 千克/格</b>",
                "喷发口当前使用的停喷阈值，已计入实例修正。休眠或喷发口被占用也会影响喷发。",
                Descriptor.DescriptorType.Effect,false));
        }
    }
}
