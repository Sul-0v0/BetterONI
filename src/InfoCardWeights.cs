using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // No compile-time dependency on Better Info Cards or PinHover.
    internal static class InfoCardWeights {
        internal static bool Detected { get; private set; }
        static FieldInfo selectable, textInfos, drawer;
        static Type newLine;
        static MethodInfo drawAction;
        static bool warned;

        internal static void Install(Harmony harmony) {
            if (Detected) return;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                if (assembly.GetName().Name != "BetterInfoCards") continue;
                // If an update breaks compatibility, don't change the vanilla input
                // to BIC's grouping algorithm either.
                Detected = true;
                try {
                    var draw = Bind(assembly);
                    harmony.Patch(draw, transpiler: new HarmonyMethod(typeof(InfoCardWeights), "AddRow"));
                    if (!warned) UnityEngine.Debug.Log("[OxygenOptional] Weight rows enabled for " + assembly.FullName);
                } catch (Exception e) { Warn(e.Message); }
                return;
            }
        }

        static void Warn(string reason) {
            if (warned) return;
            warned = true;
            UnityEngine.Debug.LogWarning("[OxygenOptional] Skipping Better Info Cards weight row: " + reason);
        }

        static MethodInfo Bind(Assembly assembly) {
            var card = assembly.GetType("BetterInfoCards.InfoCard", true);
            var actions = assembly.GetType("BetterInfoCards.DrawActions", true);
            newLine = assembly.GetType("BetterInfoCards.DrawActions+NewLine", true);
            var group = typeof(List<>).MakeGenericType(card);
            var draw = card.GetMethod("Draw", new[] { group, typeof(int) });
            drawAction = actions.GetMethod("Draw", new[] { group });
            selectable = card.GetField("selectable");
            textInfos = card.GetField("textInfos");
            drawer = assembly.GetType("BetterInfoCards.InterceptHoverDrawer", true).GetField("drawerInstance");
            if (draw == null || draw.IsStatic || draw.ReturnType != typeof(void) ||
                drawAction == null || drawAction.IsStatic || drawAction.ReturnType != typeof(void) ||
                !actions.IsAssignableFrom(newLine) ||
                selectable == null || selectable.IsStatic || selectable.FieldType != typeof(KSelectable) ||
                textInfos == null || textInfos.IsStatic || !typeof(IDictionary).IsAssignableFrom(textInfos.FieldType) ||
                drawer == null || !drawer.IsStatic || drawer.FieldType != typeof(HoverTextDrawer))
                throw new MissingMemberException("Unrecognized InfoCard.Draw or card fields");
            return draw;
        }

        // Registering an AddConverter<T> doesn't create a row. Adding a textInfo
        // earlier would change group keys. At Draw, grouping and selection are final
        // but the existing shadow bar, column layout and PinHover hit area are open.
        static IEnumerable<CodeInstruction> AddRow(IEnumerable<CodeInstruction> instructions, ILGenerator generator) {
            var code = new List<CodeInstruction>(instructions);
            var end = AccessTools.DeclaredMethod(typeof(HoverTextDrawer), "EndShadowBar", Type.EmptyTypes);
            var write = AccessTools.DeclaredMethod(typeof(InfoCardWeights), "BeforeBreak");
            int action = code.FindIndex(c => c.Calls(drawAction));
            int close = code.FindIndex(c => c.Calls(end));
            if (action < 1 || close <= action || code.FindLastIndex(c => c.Calls(drawAction)) != action ||
                code.FindLastIndex(c => c.Calls(end)) != close || code.Exists(c => c.Calls(write)) ||
                code[action - 1].opcode != OpCodes.Ldarg_1 || code[action - 1].labels.Count != 0 ||
                !code[close - 1].LoadsField(drawer) || code[close].labels.Count != 0) {
                Warn("Unrecognized InfoCard.Draw layout");
                return code;
            }
            // Per invocation, including pinned refreshes. Preserve BIC's original
            // instructions and objects, even when it inserts a title suffix (#2).
            var attempted = generator.DeclareLocal(typeof(bool));
            foreach (int index in new[] { close, action - 1 }) {
                code.InsertRange(index, new[] {
                    new CodeInstruction(index == close ? OpCodes.Ldnull : OpCodes.Dup),
                    new CodeInstruction(OpCodes.Ldloca, attempted),
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldarg_1),
                    new CodeInstruction(OpCodes.Ldsfld, drawer),
                    new CodeInstruction(OpCodes.Call, write)
                });
            }
            return code;
        }

        // A null action marks EndShadowBar, the fallback for a title-only card.
        static void BeforeBreak(object action, ref bool attempted, object visible, IList cards, HoverTextDrawer target) {
            if (attempted || (action != null && action.GetType() != newLine)) return;
            attempted = true;
            try {
                if (target == null || cards == null || cards.Count == 0) return;
                var rows = (IDictionary)textInfos.GetValue(visible);
                if (rows == null || !rows.Contains("Title")) return;
                bool hasTotal = rows.Contains(Db.Get().MiscStatusItems.OreMass.Id);
                string suffix = Weight(cards, hasTotal);
                if (string.IsNullOrEmpty(suffix) || SelectTool.Instance == null) return;
                var config = SelectTool.Instance.GetComponent<HoverTextConfiguration>();
                if (config == null || config.Styles_BodyText.Standard == null) return;
                target.NewLine(26);
                target.DrawText(suffix, config.Styles_BodyText.Standard);
            } catch (Exception e) { Warn(e.Message); }
        }

        static string Weight(IList cards, bool hasTotal) {
            var group = cards.Count == 1 ? null : new List<GameObject>(cards.Count);
            for (int i = 0; i < cards.Count; ++i) {
                if (cards[i] == null) return null;
                var member = (KSelectable)selectable.GetValue(cards[i]);
                if (member == null || member.gameObject == null) return null;
                if (group == null) return ItemWeights.Suffix(member.gameObject, hasTotal);
                group.Add(member.gameObject);
            }
            return ItemWeights.Suffix(group, hasTotal);
        }
    }
}
