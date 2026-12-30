using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ItemWeights {
        static bool warned;

        internal static void Install(Harmony h) {
            Hook(h, typeof(SimpleInfoScreen), "RefreshInfoPanel", "AddDetails", true);
            if (!InfoCardWeights.Detected)
                Hook(h, typeof(SelectToolHoverTextCard), "UpdateHoverElements", "NamedItem");
            Hook(h, typeof(SimpleInfoScreen), "RefreshMovePanel", "NamedItem");
            Hook(h, typeof(SimpleInfoScreen), "BuildDisplayStrings", "StoredItem");
            Hook(h, typeof(SimpleInfoScreen), "RefreshStoragePanel", "StoredGroups");
            InstallAmounts(h);
            InstallInventory(h);
        }

        static void Hook(Harmony h, Type owner, string name, string patch, bool prefix = false) {
            try {
                MethodInfo method = AccessTools.DeclaredMethod(owner, name);
                if (method == null) throw new MissingMethodException(name);
                var edit = new HarmonyMethod(typeof(ItemWeights), patch) { priority = Priority.Last };
                if (prefix) h.Patch(method, prefix: edit);
                else h.Patch(method, transpiler: edit);
            } catch (Exception e) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Skipping weight display in " + name + ": " + e.Message);
            }
        }

        static void Warn(Exception e) {
            if (warned) return;
            warned = true;
            UnityEngine.Debug.LogWarning("[OxygenOptional] Incomplete item weight data. " + e.Message);
        }

        static List<CodeInstruction> Unchanged(List<CodeInstruction> code, MethodBase source) {
            UnityEngine.Debug.LogWarning("[OxygenOptional] Weight display skipped, unexpected method: " + source);
            return code;
        }

        static bool Read(GameObject item, ref WeightReading reading, bool group) {
            if (item == null) return false;
            KPrefabID id = item.GetComponent<KPrefabID>();
            if (id == null || !Assets.IsTagCountable(id.PrefabTag)) return false;
            PrimaryElement pe = item.GetComponent<PrimaryElement>();
            if (pe == null) return false;
            return group ? reading.AddMember(item.GetInstanceID(), pe.Units, pe.Mass, pe.MassPerUnit)
                         : reading.Add(pe.Units, pe.Mass, pe.MassPerUnit);
        }

        internal static string Suffix(IEnumerable<GameObject> items, bool hasTotal = false) {
            if (items == null) return "";
            try {
                var value = new WeightReading();
                foreach (GameObject item in items)
                    if (!Read(item, ref value, true)) return "";
                return value.Suffix(hasTotal);
            } catch (Exception e) { Warn(e); return ""; }
        }

        internal static string Suffix(GameObject item, bool hasTotal = false) {
            try {
                var value = new WeightReading();
                return Read(item, ref value, false) ? value.Suffix(hasTotal) : "";
            } catch (Exception e) { Warn(e); return ""; }
        }

        static string ItemSuffix(GameObject item) {
            try {
                var value = new WeightReading();
                if (!Read(item, ref value, false)) return "";
                KSelectable selectable = item.GetComponent<KSelectable>();
                return value.Suffix(selectable != null && selectable.HasStatusItem(Db.Get().MiscStatusItems.OreMass));
            } catch (Exception e) { Warn(e); return ""; }
        }

        // The same panel commits its rows on every stock refresh. No listener on
        // selected objects, no stale row when a stack disappears or size changes.
        static void AddDetails(CollapsibleDetailContentPanel targetPanel, GameObject targetEntity) {
            string suffix = ItemSuffix(targetEntity);
            if (suffix.Length == 0 || targetPanel == null) return;
            try {
                targetPanel.SetLabel("Hj341.OxygenOptional.Weight",
                    GameUtil.GetUnitFormattedName(targetEntity, false) + "\n" + suffix, "");
            } catch (Exception e) { Warn(e); }
        }

        static string HoverName(GameObject item, bool upper) {
            return GameUtil.GetUnitFormattedName(item, upper) + ItemSuffix(item);
        }
        static string MoveName(GameObject item, bool upper) {
            return GameUtil.GetUnitFormattedName(item, upper) + Suffix(item, true);
        }

        // Replace a call in the drawing method, never the shared naming function.
        static IEnumerable<CodeInstruction> NamedItem(IEnumerable<CodeInstruction> instructions, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            MethodInfo format = AccessTools.DeclaredMethod(typeof(GameUtil), "GetUnitFormattedName",
                new[] {typeof(GameObject), typeof(bool)});
            int at = code.FindIndex(i => i.Calls(format));
            if (at < 0 || at != code.FindLastIndex(i => i.Calls(format))) return Unchanged(code, original);
            string wrapper = original.DeclaringType == typeof(SimpleInfoScreen) ? "MoveName" : "HoverName";
            code[at] = new CodeInstruction(code[at]) { operand = AccessTools.DeclaredMethod(typeof(ItemWeights), wrapper) };
            return code;
        }
    }
}
