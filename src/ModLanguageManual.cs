using System;
using System.Reflection;
using HarmonyLib;

namespace OxygenOptional {
    internal static partial class ModLanguage {
        static void Manual(Harmony h,Assembly a) {
            // Let the mod load its own .po first. It then expands the keywords and
            // publishes the expanded fields under a second set of PLib keys.
            var strings=a.GetType("NoManualDelivery.STRINGS");
            if(strings==null) return;
            var replace=AccessTools.DeclaredMethod(strings,"DoReplacement",Type.EmptyTypes);
            if(replace!=null && replace.IsStatic) {
                h.Patch(replace,
                    prefix:new HarmonyMethod(typeof(ModLanguage),"BeforeManualText"){priority=Priority.Last},
                    postfix:new HarmonyMethod(typeof(ModLanguage),"AfterManualText"){priority=Priority.Last});
            } else {
                ManualText(strings);
                ManualDefaults(strings);
            }

            var screen=a.GetType("NoManualDelivery.Automatable2SideScreen");
            var init=screen==null?null:AccessTools.DeclaredMethod(screen,"OnPrefabInit",Type.EmptyTypes);
            if(init!=null && typeof(UnityEngine.Component).IsAssignableFrom(screen))
                h.Patch(init,postfix:new HarmonyMethod(typeof(ModLanguage),"ManualTips"){priority=Priority.Last});

            // Only the copy of PLib bundled with this mod. Never rename KMod.Mod.
            var info=a.GetType("PeterHan.PLib.Options.ModDialogInfo");
            var title=info==null?null:AccessTools.DeclaredPropertyGetter(info,"Title");
            if(title!=null && title.ReturnType==typeof(string))
                h.Patch(title,postfix:new HarmonyMethod(typeof(ModLanguage),"ManualTitle"));
        }

        static void ManualTitle(ref string __result) {
            __result=Title("Sanchozz.ONIMods.NoManualDelivery",__result);
        }

        static void BeforeManualText(MethodBase __originalMethod) {
            Entry.Attempt("No Manual Delivery text",delegate { ManualText(__originalMethod.DeclaringType); });
        }
        static void AfterManualText(MethodBase __originalMethod) {
            Entry.Attempt("No Manual Delivery defaults",delegate { ManualDefaults(__originalMethod.DeclaringType); });
        }
        static void ManualDefaults(Type t) {
            // DoReplacement copies CHORESDEFAULT into the initially empty ITEMSDEFAULT
            // field, leaving its first registry key empty. Distinguish the two now,
            // before the mod publishes the final option names for PLib.
            var options=t.GetNestedType("OPTIONS");
            if(options==null) return;
            const string source="Turn it on for newly built Buildings";
            Field(options.GetNestedType("CHORESDEFAULT"),"NAME",source,"新建建筑默认启用智能存入");
            FieldWithKey(options.GetNestedType("ITEMSDEFAULT"),"NAME",source,"新建建筑默认启用智能取走","");
        }

        static void ManualText(Type t) {
            Field(t,"ALLOWMANUALSTORE","Allow Manual Storage","允许手动存入");
            Field(t,"ALLOWMANUALPIKUP","Allow Manual Pickup","允许手动取走");
            Field(t,"AUTOMATABLE_TOOLTIP","Allow only if the {SOLIDTRANSFERARM} can't do it in a certain time",
                "优先由{SOLIDTRANSFERARM}处理，超时后才允许复制人接手。");
            var options=t.GetNestedType("OPTIONS");
            if(options==null) return;
            var food=options.GetNestedType("ALLOWALWAYSPICKUPEDIBLE");
            Field(food,"NAME","Duplicants can always pick up Food and Medicine","始终允许复制人取用食物和药品");
            Field(food,"TOOLTIP","Duplicants will ignore the {ALLOWMANUALBUTTON} checkbox when picking up food and medicine to eat it.",
                "复制人为自己取餐或拿药时，不受「{ALLOWMANUALBUTTON}」限制。");
            var bottles=options.GetNestedType("ALLOWTRANSFERARMPICKUPGASLIQUID");
            Field(bottles,"NAME","{SOLIDTRANSFERARM} can pick up and deliver liquid/gas Bottles and Canisters",
                "允许{SOLIDTRANSFERARM}拾取和运送液桶与气罐");
            Field(bottles,"TOOLTIP","Also adds the {ALLOWMANUALBUTTON} checkbox to the Pitcher Pump, Canister Filler, Bottle Emptier and Canister Emptier.",
                "同时为手压泵、气体装罐器、液桶排倒器和气罐排倒器添加「{ALLOWMANUALBUTTON}」选项。");
            Field(options.GetNestedType("HOLDMODE"),"CATEGORY","★ Intellectual mode","★ 智能模式");
            Field(options.GetNestedType("LABEL"),"NAME",
                "Additional the {ALLOWMANUALBUTTON} checkbox mode with ★\nDuplicants will deliver or pick up items to or from these Buildings\nonly if the {SOLIDTRANSFERARM} can't do it in a certain time.",
                "将「{ALLOWMANUALBUTTON}」切换到 ★ 后，优先由{SOLIDTRANSFERARM}搬运。\n超时后，复制人才可以向建筑存入物品或从中取走物品。");
            Field(options.GetNestedType("CHORES"),"NAME","Enable for "+STRINGS.UI.FormatAsKeyWord("Supplying")+" to Buildings",
                "向建筑"+STRINGS.UI.FormatAsKeyWord("存入")+"物品时启用智能模式");
            Field(options.GetNestedType("ITEMS"),"NAME",
                "Enable for "+STRINGS.UI.FormatAsKeyWord("Pickup")+" Items on the floor or from {STORAGELOCKER}-like Buildings",
                "从地面或{STORAGELOCKER}等建筑"+STRINGS.UI.FormatAsKeyWord("取走")+"物品时启用智能模式");
            Field(options.GetNestedType("TIMEOUT"),"NAME","Timeout","等待时间（秒）");
        }

        // The shared vanilla label may be shown for either direction. The peer
        // creates two distinct checkboxes once, then reuses them across buildings.
        static void ManualTips(UnityEngine.Component __instance) {
            foreach(var tip in __instance.GetComponentsInChildren<ToolTip>(true)) {
                if(tip.multiStringCount!=1 || tip.OnToolTip!=null || tip.OnComplexToolTip!=null) continue;
                string text=tip.GetMultiString(0),updated=ManualTip(tip.name,text);
                if(updated!=text) tip.SetSimpleTooltip(updated);
            }
        }
        static string ManualTip(string name,string text) {
            const string original="允许复制人手动管理这些存储材料";
            if(text==null || (text!=original && !text.StartsWith(original+"\n",StringComparison.Ordinal))) return text;
            string line;
            if(name=="Automatable_Store") line="允许复制人将物品存入此建筑，不影响取走。";
            else if(name=="Automatable_Pikup") line="允许复制人从此建筑取走物品，不影响存入。";
            else return text;
            return line+text.Substring(original.Length);
        }
    }
}
