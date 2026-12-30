using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ItemWeights {
        static string SingleTip(KPrefabID id) {
            try {
                var value = new WeightReading();
                if (id == null || !Read(id.gameObject, ref value, false)) return "";
                return "\n" + value.StorageTip("");
            } catch (Exception e) { Warn(e); return ""; }
        }

        // Keep name, temperature and quantity in the three fixed-width columns.
        // Append to the row's tooltip using the game's own string -> span -> Append
        // pair. Its ref struct builder cannot be boxed or passed to old C# compilers.
        static IEnumerable<CodeInstruction> StoredItem(IEnumerable<CodeInstruction> instructions, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            var args = original.GetParameters();
            if (!original.IsStatic || args.Length != 7 || args[0].ParameterType != typeof(KPrefabID)
                || args[5].Name != "tooltip" || !args[5].ParameterType.IsByRef
                || code.FindAll(i => i.opcode == OpCodes.Ret).Count != 1
                || code[code.Count-1].opcode != OpCodes.Ret) return Unchanged(code, original);
            var builder = args[5].ParameterType.GetElementType();
            for (int i = 0; i + 1 < code.Count; i++) {
                var span = code[i].operand as MethodInfo;
                var append = code[i+1].operand as MethodInfo;
                if (span == null || span.DeclaringType != typeof(string) || span.Name != "op_Implicit"
                    || append == null || append.DeclaringType != builder || append.Name != "Append"
                    || append.IsStatic || append.GetParameters().Length != 1
                    || append.GetParameters()[0].ParameterType != span.ReturnType) continue;
                code[code.Count-1] = new CodeInstruction(code[code.Count-1]) { opcode = OpCodes.Ldarg_S, operand = (byte)5 };
                code.Add(new CodeInstruction(OpCodes.Ldarg_0));
                code.Add(CodeInstruction.Call(typeof(ItemWeights), "SingleTip"));
                code.Add(new CodeInstruction(OpCodes.Call, span));
                code.Add(new CodeInstruction(OpCodes.Call, append));
                code.Add(new CodeInstruction(OpCodes.Ret));
                return code;
            }
            return Unchanged(code, original);
        }

        // The dictionary lives on the RefreshStoragePanel stack only. Its keys are
        // the game's own ItemCategory objects, so filtered-out stores never enter.
        static void Collect(ref Dictionary<object,WeightReading> rows, object key, PrimaryElement pe) {
            try {
                if (pe == null || key == null) return;
                KPrefabID id = pe.GetComponent<KPrefabID>();
                if (id == null || !Assets.IsTagCountable(id.PrefabTag)) return;
                if (rows == null) rows = new Dictionary<object,WeightReading>();
                WeightReading value;
                rows.TryGetValue(key, out value);
                value.AddMember(pe.gameObject.GetInstanceID(), pe.Units, pe.Mass, pe.MassPerUnit);
                rows[key] = value;
            } catch (Exception e) { Warn(e); rows = null; }
        }

        static string GroupTip(string text, Dictionary<object,WeightReading> rows, object key) {
            WeightReading value;
            return rows != null && key != null && rows.TryGetValue(key, out value) ? value.StorageTip(text) : text;
        }

        // Locate both the accumulation and the tooltip before modifying either.
        // The exact locals below are checked by type, not by an assumed slot index.
        static IEnumerable<CodeInstruction> StoredGroups(IEnumerable<CodeInstruction> instructions,
                                                         ILGenerator generator, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            Type category = typeof(SimpleInfoScreen).GetNestedType("ItemCategory", BindingFlags.NonPublic | BindingFlags.Public);
            if (category == null) return Unchanged(code, original);
            int add = -1, get = -1, tip = -1;
            for (int i = 2; i < code.Count; ++i) {
                var field = code[i].operand as FieldInfo;
                if (field != null && field.DeclaringType == category && code[i].opcode == OpCodes.Stfld
                    && field.Name == "lastPEInstance" && field.FieldType == typeof(PrimaryElement)) {
                    if (add >= 0) return Unchanged(code, original);
                    add = i;
                }
                var method = code[i].operand as MethodInfo;
                if (method != null && method.DeclaringType == category && method.Name == "get_usingUnits") {
                    if (get >= 0) return Unchanged(code, original);
                    get = i;
                }
                var ctor = code[i].operand as ConstructorInfo;
                if (ctor != null && ctor.DeclaringType.DeclaringType == typeof(SimpleInfoScreen)
                    && ctor.DeclaringType.Name == "StorageCollapsibleRowData" && code[i-1].opcode == OpCodes.Ldstr) {
                    if (tip >= 0) return Unchanged(code, original);
                    tip = i;
                }
            }
            if (add < 0 || get <= add || tip <= get || !Loads(code[add-2], category)
                || !Loads(code[add-1], typeof(PrimaryElement)) || !Loads(code[get-1], category))
                return Unchanged(code, original);
            var rows = generator.DeclareLocal(typeof(Dictionary<object,WeightReading>));
            code.InsertRange(tip, new[] {
                new CodeInstruction(OpCodes.Ldloc, rows), code[get-1].Clone(),
                CodeInstruction.Call(typeof(ItemWeights), "GroupTip")
            });
            code.InsertRange(add+1, new[] {
                new CodeInstruction(OpCodes.Ldloca, rows), code[add-2].Clone(), code[add-1].Clone(),
                CodeInstruction.Call(typeof(ItemWeights), "Collect")
            });
            return code;
        }

        static bool Loads(CodeInstruction c, Type type) {
            var local = c.operand as LocalBuilder;
            return (c.opcode == OpCodes.Ldloc_S || c.opcode == OpCodes.Ldloc)
                && local != null && local.LocalType == type;
        }
    }
}
