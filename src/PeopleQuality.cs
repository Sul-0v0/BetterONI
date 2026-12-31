using System;
using System.Collections.Generic;
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace OxygenOptional {
    // These settings are individual opt-ins. A changed game API in one panel must
    // not prevent registration of unrelated screens.
    internal static partial class PeopleQuality {
        static HarmonyMethod Patch(string method) { return new HarmonyMethod(typeof(PeopleQuality),method); }
        internal static void Install(Harmony h, Settings s) {
            if(s.Get("NeuralVacillator")==1) Entry.Attempt("neural vacillator",delegate { NeuralVacillator.Install(h); });
            if(s.Get("RoomReasons")==1) Entry.Attempt("room conditions",delegate {
                h.Patch(AccessTools.Method(typeof(RoomDetails),"AppendRoomDetailString"),
                    transpiler:new HarmonyMethod(typeof(PeopleQuality),"AppendReason"){priority=Priority.Last});
            });
            if(s.Get("DietScroll")==1) Entry.Attempt("food scroll",delegate {
                // RefreshRows first marks the old rows obsolete while the header
                // still has its original layout. Patching RefreshRows itself
                // would disable Moono's lazy table updates across every panel.
                h.Patch(AccessTools.DeclaredMethod(typeof(TableScreen),"ObsoleteRows",Type.EmptyTypes),
                    postfix:Patch("QueueFoodRefresh"));
                h.Patch(AccessTools.Method(typeof(TableScreen),"OnShow"),postfix:Patch("FoodVisibility"));
                foreach(var nested in typeof(TableRow).GetNestedTypes(BindingFlags.NonPublic|BindingFlags.Public)){
                    if(AccessTools.Field(nested,"screen")==null) continue;
                    foreach(var callback in AccessTools.GetDeclaredMethods(nested)){
                        if(callback.Name!="<ConfigureAsWorldDivider>b__0" && callback.Name!="<ConfigureContent>b__0") continue;
                        if(callback.GetParameters().Length==1 && callback.GetParameters()[0].ParameterType==typeof(Vector2))
                            h.Patch(callback,prefix:Patch("AcceptFoodScroll"));
                    }
                }
            });
            if(s.Get("StaffSize")==1) Entry.Attempt("table height",delegate {
                h.Patch(AccessTools.Method(typeof(TableScreen),"OnShow"),postfix:Patch("SizeTable"));
            });
        }

        static void QueueFoodRefresh(TableScreen __instance,Dictionary<string,TableColumn> ___columns) {
            if(!(__instance is ConsumablesTableScreen)) return;
            FoodPosition position;
            BeforeFoodRefresh(__instance,___columns,out position);
            // RestoreFood yields until the next frame, after the new rows exist.
            AfterFoodRefresh(__instance,position);
        }

        // Read only the current room and the game's own constraints. In particular,
        // a higher priority cannot explain away an already failed constraint.
        static string RoomExplanation(Room room) {
            if(room==null || room.cavity==null || room.roomType==null) return null;
            var types=Db.Get().RoomTypes;
            var current=room.roomType;
            var nature=types.NatureReserve;
            if(nature==null || nature.primary_constraint==null || !nature.primary_constraint.isSatisfied(room)) return null;
            if(current==nature) return "当前房型　"+current.Name+"（条件满足）";
            if(nature.additional_constraints!=null) {
                foreach(var requirement in nature.additional_constraints) {
                    if(requirement==null || requirement.isSatisfied(room)) continue;
                    return "当前房型　"+current.Name+"\n"+nature.Name+"未满足　"+requirement.name;
                }
            }
            // Even two complete sets of requirements can be mutually ambiguous.
            // Do not substitute the highest numeric priority for the selected type.
            var lab=types.Laboratory;
            if(current==types.Neutral && lab!=null &&
                lab.isSatisfactory(room)==RoomType.RoomIdentificationResult.all_satisfied &&
                nature.isSatisfactory(room)==RoomType.RoomIdentificationResult.all_satisfied &&
                types.HasAmbiguousRoomType(room,nature,lab) && types.HasAmbiguousRoomType(room,lab,nature))
                return "当前房型　"+current.Name+"\n同时满足"+nature.Name+"和"+lab.Name+"条件"+
                    "\n两种房型冲突，优先级（"+nature.priority+"、"+lab.priority+"）未能排除冲突";
            if(current!=types.Neutral && current.priority>nature.priority &&
                current.isSatisfactory(room)==RoomType.RoomIdentificationResult.all_satisfied &&
                nature.isSatisfactory(room)==RoomType.RoomIdentificationResult.all_satisfied)
                return "同时满足"+nature.Name+"和"+current.Name+"条件\n"+current.Name+"优先级更高（"+current.priority+" > "+nature.priority+"）";
            return null;
        }
        static bool roomError;
        static string ReasonLine(Room room) {
            try {
                string reason=RoomExplanation(room);
                return String.IsNullOrEmpty(reason)?String.Empty:"\n"+reason;
            } catch(Exception e) {
                if(!roomError) { roomError=true; UnityEngine.Debug.LogWarning("[OxygenOptional] room detail "+e.Message); }
                return String.Empty;
            }
        }
        // The project compiler predates ref structs. Keep the game's builder on
        // its original stack, reusing its own String -> ReadOnlySpan -> Append.
        static IEnumerable<CodeInstruction> AppendReason(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            if(code.FindAll(op=>op.opcode==OpCodes.Ret).Count!=1) return Entry.Keep(code,"Room details");
            for(int i=0;i+2<code.Count;i++) {
                var cast=code[i+1].operand as MethodInfo;
                var append=code[i+2].operand as MethodInfo;
                if(code[i].opcode!=OpCodes.Ldstr || !System.Object.Equals(code[i].operand,"<b>") ||
                    cast==null || cast.Name!="op_Implicit" || cast.DeclaringType!=typeof(string) ||
                    append==null || append.Name!="Append" || append.DeclaringType.Name!="KleiStringBuilder") continue;
                for(int j=code.Count-1;j>i+2;j--) {
                    if(code[j].opcode!=OpCodes.Ret) continue;
                    code[j]=new CodeInstruction(code[j]);
                    var first=new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[j]);
                    code.InsertRange(j,new[]{
                        first,new CodeInstruction(OpCodes.Ldarg_1),
                        new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PeopleQuality),"ReasonLine")),
                        new CodeInstruction(OpCodes.Call,cast),new CodeInstruction(OpCodes.Call,append)
                    });
                }
                return code;
            }
            return Entry.Keep(code,"Room details");
        }
    }
}






