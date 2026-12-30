using System.Collections.Generic;
using HarmonyLib;
using System.Reflection.Emit;

namespace OxygenOptional {
    internal static class HaulingLanguage {
        static readonly Dictionary<string,string> labels=new Dictionary<string,string> {
            {"Enable Auto-Drop","开启满载自动移除"},
            {"Disable Auto-Drop","关闭满载自动移除"},
            {"When enabled, automatically remove hauling point and drop items when storage is full","装满后自动移除搬运点，把物品留在原地。"},
            {"Cancel automatic emptying when full","装满后保留搬运点，等待手动移除。"},
            {"Enable Auto-Spill","开启移除时释放气液"},
            {"Disable Auto-Spill","关闭移除时释放气液"},
            {"When enabled, automatically spill liquids and gasses instead of dropping bottles when hauling point is removed","移除搬运点时，将瓶内的液体和气体直接释放到环境中。"},
            {"Drop bottles of liquids and gasses rather than spilling into the world","移除搬运点时保留瓶装液体和气体。"},
            {"Remove","移除搬运点"},
            {"Remove this hauling point and drop all items here","移除此搬运点，将物品留在原地。"},
            {"Maximum Capacity","最大容量"},
            {"Maximum mass to bring to this Hauling Point","要搬到此处的物品总质量上限"}
        };
        internal static void Install(Harmony h) {
            foreach(string type in new[]{"MoveThisHere.HaulingPoint","MoveThisHere.DeconstructableHaulingPoint"}) {
                var t=AccessTools.TypeByName(type);
                if(t==null) continue;
                foreach(var m in AccessTools.GetDeclaredMethods(t))
                    if(m.Name=="OnRefreshUserMenu" || m.Name=="GetSliderTooltip" || m.Name=="get_SliderTitleKey")
                        h.Patch(m,transpiler:new HarmonyMethod(typeof(HaulingLanguage),"Translate"){priority=Priority.Last});
            }
        }
        static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions) {
            foreach(var i in instructions) {
                yield return i;
                if(i.opcode==OpCodes.Ldstr && labels.ContainsKey((string)i.operand))
                    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(HaulingLanguage),"Local"));
            }
        }
        internal static string Local(string value) {
            string translated;
            return Localization.GetCurrentLanguageCode()=="zh_klei" && labels.TryGetValue(value,out translated)?translated:value;
        }
    }
}
