using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace OxygenOptional {
    internal static class RadiationReaction {
        internal const int Stock=133, Maximum=1200;
        static int configured;

        internal static void Install(Harmony h,int threshold) {
            if(threshold<=Stock || threshold>Maximum || !DlcManager.FeatureRadiationEnabled()) return;
            var target=FindComparison();
            if(target==null || PatchedByOther(target,h.Id) ||
               PatchedByOther(typeof(RadiationMonitor).TypeInitializer,h.Id) ||
               PatchedByOther(AccessTools.DeclaredMethod(typeof(RadiationMonitor),"CheckRadiationLevel",
                   new[]{typeof(RadiationMonitor.Instance),typeof(float)}),h.Id)) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Radiation reaction changed. Keeping existing behavior.");
                return;
            }
            configured=threshold;
            h.Patch(target,transpiler:new HarmonyMethod(typeof(RadiationReaction),"RaiseThreshold"){priority=Priority.Last});
        }

        static bool PatchedByOther(MethodBase method,string owner) {
            if(method==null) return true;
            var info=Harmony.GetPatchInfo(method);
            if(info!=null) foreach(var id in info.Owners) if(id!=owner) return true;
            return false;
        }

        // Identify the callback by the field it initializes, without forcing
        // RadiationMonitor's type initializer or relying on compiler numbering.
        static MethodInfo FindComparison() {
            var init=typeof(RadiationMonitor).TypeInitializer;
            var field=AccessTools.Field(typeof(RadiationMonitor),"COMPARE_REACT");
            if(init==null || field==null) return null;
            var code=PatchProcessor.GetOriginalInstructions(init);
            MethodInfo result=null;
            for(int i=0;i<code.Count;i++) {
                if(code[i].opcode!=OpCodes.Stsfld || !field.Equals(code[i].operand)) continue;
                if(result!=null || i<2 || code[i-1].opcode!=OpCodes.Newobj || code[i-2].opcode!=OpCodes.Ldftn) return null;
                var method=code[i-2].operand as MethodInfo;
                if(method==null || method.IsStatic || method.DeclaringType.DeclaringType!=typeof(RadiationMonitor) ||
                   method.ReturnType!=typeof(bool)) return null;
                var args=method.GetParameters();
                if(args.Length!=2 || args[0].ParameterType!=typeof(RadiationMonitor.Instance) ||
                   args[1].ParameterType!=typeof(float)) return null;
                result=method;
            }
            return result;
        }

        // 766861: absorbed rads/cycle >= 133 * difficultySettingMod. The
        // exposure timer, dose, illness reactions and their timers live outside
        // this predicate. Leave the entire chain unchanged on a later rewrite.
        static IEnumerable<CodeInstruction> RaiseThreshold(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            var difficulty=AccessTools.Field(typeof(RadiationMonitor.Instance),"difficultySettingMod");
            if(configured<=Stock || configured>Maximum || difficulty==null || code.Count!=9 ||
               code[0].opcode!=OpCodes.Ldarg_2 || code[1].opcode!=OpCodes.Ldc_R4 ||
               !object.Equals(code[1].operand,(float)Stock) || code[2].opcode!=OpCodes.Ldarg_1 ||
               code[3].opcode!=OpCodes.Ldfld || !difficulty.Equals(code[3].operand) ||
               code[4].opcode!=OpCodes.Mul || code[5].opcode!=OpCodes.Clt_Un ||
               code[6].opcode!=OpCodes.Ldc_I4_0 || code[7].opcode!=OpCodes.Ceq || code[8].opcode!=OpCodes.Ret)
                return Entry.Keep(code,"Radiation reaction");
            code[1]=new CodeInstruction(code[1]){operand=(float)configured};
            return code;
        }
    }
}
