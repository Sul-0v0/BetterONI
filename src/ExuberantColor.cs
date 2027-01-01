using System;
using HarmonyLib;
using Klei.AI;

namespace OxygenOptional {
    internal static class ExuberantColor {
        internal static void Install(Harmony harmony) {
            var method=AccessTools.DeclaredMethod(typeof(PlantMutation),"VisualSymbolTint",
                new[]{typeof(string),typeof(float),typeof(float),typeof(float)});
            if(method==null || method.ReturnType!=typeof(PlantMutation))
                throw new MissingMethodException("PlantMutation.VisualSymbolTint");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(ExuberantColor),"RegisterTint"));
        }

        // Filter only the two vanilla entries while the mutation database is built.
        // No white override on the plant: keep other mods' colours and native FX.
        static bool RegisterTint(PlantMutation __instance,string __0,float __1,float __2,float __3,
            ref PlantMutation __result) {
            if(__instance.Id!="rottenHeaps" || (__0!="swap_crop01" && __0!="swap_crop02") ||
                __1!=-0.2f || __2!=-0.1f || __3!=-0.5f) return true;
            __result=__instance; // Preserve the chained mutation definition.
            return false;
        }
    }
}
