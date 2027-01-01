using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace OxygenOptional {
    internal static class DigBothLayers {
        // PlaceDig is also called directly by automatic falling-sand orders.
        // Only the player's regular mark action owns this request.
        [ThreadStatic] static int markedCellPlusOne;

        internal static void Install(Harmony harmony) {
            var args=new[]{typeof(int),typeof(int)};
            var type=typeof(DigBothLayers);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(DigTool),"PlaceDig",args),
                transpiler:new HarmonyMethod(type,"IncludeCoveredWall"){priority=Priority.Last});
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Klei.Input.MarkCellDigAction),"Dig",args),
                prefix:new HarmonyMethod(type,"Begin"),finalizer:new HarmonyMethod(type,"End"));
        }

        static void Begin(int __0,out int __state) {
            __state=markedCellPlusOne;
            markedCellPlusOne=__0+1;
        }
        static void End(int __state) { markedCellPlusOne=__state; }

        static bool CanMine(Element element) {
            return element!=null && element.IsSolid && element.hardness!=byte.MaxValue && !Diggable.Undiggable(element);
        }
        // Called only after HasBackwall. The native wall filter is still ANDed
        // with this answer. An exposed wall keeps the stock decision unchanged.
        static bool ExposedOrSelected(bool exposed,bool tiles,int cell) {
            if(exposed) return true;
            if(!tiles || markedCellPlusOne==0 || markedCellPlusOne!=cell+1 || !Grid.IsWorldValidCell(cell)) return false;
            return CanMine(Grid.Element[cell]) && CanMine(BackwallManager.At(cell).Element) &&
                Grid.Objects[cell,(int)ObjectLayer.Backwall]==null &&
                Grid.Objects[cell,(int)ObjectLayer.ReplacementBackwall]==null;
        }

        // Expand only "HasBackwall(cell) && !naturalSolid" in PlaceDig, before
        // the shared new/existing-order paths. Diggable owns both serialized
        // bits, skill checks, layer transitions, cancellation and priority.
        static int FindGate(List<CodeInstruction> code) {
            var tiles=AccessTools.Field(typeof(ToolParameterMenu.FILTERLAYERS),"TILES");
            var walls=AccessTools.Field(typeof(ToolParameterMenu.FILTERLAYERS),"NATURALBACKWALL");
            var active=AccessTools.DeclaredMethod(typeof(FilteredDragTool),"IsActiveLayer",new[]{typeof(string)});
            var hasWall=AccessTools.DeclaredMethod(typeof(BackwallManager),"HasBackwall",new[]{typeof(int)});
            int at=-1;
            bool tileFilter=false,wallFilter=false;
            for(int i=2;i<code.Count;i++) {
                if(code[i].opcode==OpCodes.Stloc_0)
                    tileFilter=code[i-1].Calls(active) && code[i-2].LoadsField(tiles);
                if(code[i].Calls(active) && code[i-1].LoadsField(walls)) wallFilter=true;
                if(!code[i].Calls(hasWall)) continue;
                if(at>=0 || !tileFilter || !wallFilter || i+10>=code.Count || code[i-1].opcode!=OpCodes.Ldarg_0 ||
                    (code[i+1].opcode!=OpCodes.Brfalse_S && code[i+1].opcode!=OpCodes.Brfalse) ||
                    code[i+2].opcode!=OpCodes.Ldloc_1 || code[i+3].opcode!=OpCodes.Ldc_I4_0 ||
                    code[i+4].opcode!=OpCodes.Ceq ||
                    (code[i+5].opcode!=OpCodes.Br_S && code[i+5].opcode!=OpCodes.Br) ||
                    code[i+6].opcode!=OpCodes.Ldc_I4_0 || code[i+7].opcode!=OpCodes.Stloc_2 ||
                    code[i+8].opcode!=OpCodes.Ldloc_2 || code[i+9].opcode!=OpCodes.And ||
                    code[i+10].opcode!=OpCodes.Stloc_3) return -1;
                at=i+5;
            }
            return at;
        }
        static IEnumerable<CodeInstruction> IncludeCoveredWall(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            int at=FindGate(code);
            if(at<0) UnityEngine.Debug.LogWarning("[OxygenOptional] Unrecognized dig filters, retaining stock behavior.");
            else code.InsertRange(at,new[]{
                new CodeInstruction(OpCodes.Ldloc_0),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call,AccessTools.DeclaredMethod(typeof(DigBothLayers),"ExposedOrSelected"))
            });
            return code;
        }
    }
}
