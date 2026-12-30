using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace OxygenOptional
{
    internal static class Mining
    {
        private static float yieldFraction;

        internal static void Install(Harmony harmony, float fraction)
        {
            // Never force the vanilla rate over another mod's setting.
            if (!(fraction > 0.5f && fraction <= 10f)) return;
            MethodInfo target = AccessTools.DeclaredMethod(typeof(WorldDamage), "OnDigComplete",
                new[] { typeof(int), typeof(float), typeof(float), typeof(ushort), typeof(byte), typeof(int) });
            if (target == null || target.IsStatic || target.ReturnType != typeof(void)
                || target.GetParameters()[1].Name != "mass")
            {
                UnityEngine.Debug.LogWarning("[OxygenOptional] OnDigComplete signature changed. Skipping mining.");
                return;
            }
            yieldFraction = fraction;
            var patch = new HarmonyMethod(typeof(Mining), "ChangeYield") { priority = Priority.Last };
            harmony.Patch(target, transpiler: patch);
        }

        // Build 766861: V_2 is shared by SpawnResource and the floating mass text.
        // Keep the original mass argument intact for everyone else's patches.
        private static int FindYield(List<CodeInstruction> code)
        {
            int result = -1;
            for (int i = 0; i + 18 < code.Count; ++i)
            {
                // V_2 = mass * 0.5f; if (V_2 <= 0) return;
                if (code[i].opcode != OpCodes.Ldarg_2
                    || code[i + 1].opcode != OpCodes.Ldc_R4 || !object.Equals(code[i + 1].operand, 0.5f)
                    || code[i + 2].opcode != OpCodes.Mul || code[i + 3].opcode != OpCodes.Stloc_2
                    || code[i + 4].opcode != OpCodes.Ldloc_2 || code[i + 5].opcode != OpCodes.Ldc_R4
                    || !object.Equals(code[i + 5].operand, 0f)
                    || (code[i + 6].opcode != OpCodes.Bgt_Un_S && code[i + 6].opcode != OpCodes.Bgt_Un)
                    || code[i + 7].opcode != OpCodes.Ret) continue;

                // element.substance.SpawnResource(pos, V_2, temperature, ...).
                MethodInfo spawn = code[i + 18].operand as MethodInfo;
                if (code[i + 8].opcode != OpCodes.Ldloc_1 || code[i + 9].opcode != OpCodes.Ldfld
                    || code[i + 10].opcode != OpCodes.Ldloc_0 || code[i + 11].opcode != OpCodes.Ldloc_2
                    || code[i + 12].opcode != OpCodes.Ldarg_3 || code[i + 18].opcode != OpCodes.Callvirt
                    || spawn == null || spawn.DeclaringType != typeof(Substance)
                    || spawn.Name != "SpawnResource") continue;
                ParameterInfo[] args = spawn.GetParameters();
                if (args.Length != 8 || args[1].ParameterType != typeof(float) || args[1].Name != "mass") continue;
                if (result != -1) return -1;
                result = i + 1;
            }
            return result;
        }

        private static IEnumerable<CodeInstruction> ChangeYield(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            // Harmony can rebuild this chain later, outside our initial OnLoad.
            try
            {
                int index = FindYield(code);
                if (index < 0)
                    UnityEngine.Debug.LogWarning("[OxygenOptional] Mining yield changed or ambiguous. Keeping existing behavior.");
                else
                    code[index] = new CodeInstruction(code[index]) { operand = yieldFraction };
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Skipping mining. " + error.Message);
            }
            return code;
        }
    }
}
