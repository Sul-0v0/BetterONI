using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static class ColonyChanges {
        static int seconds;
        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(ColonyChanges),name); }
        internal static void Install(Harmony h,Settings s) {
            seconds=s.Get("ReturnSeconds");
            if(seconds>0) Entry.Attempt("camera timer",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(NotificationScreen_TemporaryActions),"CreateCameraReturnActionButton"),
                    transpiler:new HarmonyMethod(typeof(ColonyChanges),"Lifetime"){priority=Priority.Last});
            });
            if(s.Get("FastHome")==1) Entry.Attempt("home camera",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(CameraController),"CameraGoHome"),prefix:Hook("Home"));
            });
            if(s.Get("RenameWorld")==1) Entry.Attempt("planet labels",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(WorldSelector),"SpawnToggles"),postfix:Hook("AddNames"));
                h.Patch(AccessTools.DeclaredMethod(typeof(WorldSelector),"AddWorld"),postfix:Hook("AddNames"));
            });
            if(s.Get("CritterHunger")==1) Entry.Attempt("critter notification",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(CreatureCalorieMonitor),"InitializeStates"),
                    transpiler:new HarmonyMethod(typeof(ColonyChanges),"Hunger"){priority=Priority.Last});
            });
            if(s.Get("NearIdle")==1) Entry.Attempt("nearby idle",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(IdleCellQuery),"Reset"),prefix:Hook("Near"));
                IdleWander.Install(h,s.GetOrStock(Option.ByKey("SuitReturnSeconds")));
            });
            if(s.Get("PillAnimation")==1) Entry.Attempt("medicine",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(MedicinalPillWorkable),"OnSpawn"),postfix:Hook("Pill"));
            });
            if(s.Get("PodGoals")==1) Entry.Attempt("pod goals",delegate { GoalPanel.Install(h); });
        }

        static IEnumerable<CodeInstruction> Lifetime(IEnumerable<CodeInstruction> instructions) {
            var il=new List<CodeInstruction>(instructions);
            var target=AccessTools.DeclaredMethod(typeof(TemporaryActionRow),"SetLifetime");
            int at=-1;
            for(int i=1;i<il.Count;i++)
                if(target!=null && il[i].Calls(target)) {
                    if(at!=-1 || il[i-1].opcode!=OpCodes.Ldc_R4 || !object.Equals(il[i-1].operand,10f))
                        return Entry.Keep(il,"Camera return timer");
                    at=i-1;
                }
            if(at<0) return Entry.Keep(il,"Camera return timer");
            il[at]=new CodeInstruction(il[at]){operand=(float)seconds};
            return il;
        }
        // Zero means CameraController's normal SetTargetPos / bookmark speed.
        static void Home(ref float __0) { __0=0f; }

        static IEnumerable<CodeInstruction> Hunger(IEnumerable<CodeInstruction> instructions) {
            var il=new List<CodeInstruction>(instructions);
            int calls=0,at=-1; bool starvation=false;
            for(int i=0;i<il.Count;i++) {
                var field=il[i].operand as FieldInfo;
                if(field!=null && field.DeclaringType==typeof(STRINGS.CREATURES.STATUSITEMS.STARVING)) starvation=true;
                var m=il[i].operand as MethodInfo;
                if(!starvation || m==null || m.Name!="ToggleNotification" || m.IsStatic ||
                    m.ReturnType!=m.DeclaringType || m.GetParameters().Length!=1 || il[i].opcode!=OpCodes.Callvirt) continue;
                calls++; at=i;
            }
            if(calls!=1) return Entry.Keep(il,"Critter hunger notification");
            // The fluent state stays on the stack. Only discard its notification factory.
            il[at]=new CodeInstruction(il[at]){opcode=OpCodes.Pop,operand=null};
            return il;
        }
        static void Near(ref int __1) {
            // Retain the native navigation mask, safety tests and emergency chores.
            if(__1>=30 && __1<60) __1=8+__1%8;
        }
        static void Pill(MedicinalPillWorkable __instance) {
            if(__instance.overrideAnims!=null && __instance.overrideAnims.Length>0) return;
            KAnimFile file;
            if(!Assets.TryGetAnim("anim_eat_floor_kanim",out file) || file==null) return;
            // Bind to the worker for the duration of this job. Stock medicine has only a
            // state override and can lose it while the previous fetch animation blends out.
            __instance.overrideAnims=new[]{file};
            __instance.workAnims=new HashedString[]{"working_pre","working_loop"};
            __instance.workingPstComplete=new HashedString[]{"working_pst"};
            __instance.workAnimPlayMode=KAnim.PlayMode.Loop;
            __instance.synchronizeAnims=false;
        }
        static void AddNames(WorldSelector __instance) {
            foreach(var pair in __instance.worldRows) if(pair.Value!=null && pair.Value.GetComponent<PlanetLabel>()==null) AddName(pair.Value,pair.Key);
        }
        static void AddName(MultiToggle row,int id) {
            var world=ClusterManager.Instance.GetWorld(id);
            if(world==null || world.IsModuleInterior || world.GetComponent<AsteroidGridEntity>()==null) return;
            row.gameObject.AddOrGet<PlanetLabel>().world=world;
            var refs=row.GetComponent<HierarchyReferences>();
            if(refs==null) return;
            var label=refs.GetReference<LocText>("Label");
            if(label!=null) label.gameObject.AddOrGet<ToolTip>().SetSimpleTooltip("右键单击星球名称以改名");
        }
    }

    public sealed class PlanetLabel : MonoBehaviour,IPointerClickHandler {
        internal WorldContainer world;
        static readonly FieldInfo NameField=AccessTools.Field(typeof(AsteroidGridEntity),"m_name");
        public void OnPointerClick(PointerEventData e) {
            if(e.button!=PointerEventData.InputButton.Right || world==null || NameField==null) return;
            var body=world.GetComponent<AsteroidGridEntity>();
            if(body==null) return;
            SupplyDialog.Show("星球改名",226,delegate(SupplyDialog d) {
                var input=d.ui.Search(d.body,20,69,506);
                input.placeholder.gameObject.SetActive(false); input.characterLimit=24; input.text=body.Name;
                d.Line("最多 24 个字符。名称保存在当前存档中。",20,111,506,Controls.Light);
                var save=d.Btn("确认改名",386,140,Controls.Rose,delegate {
                    if(body!=null && Valid(input.text)) Rename(body,input.text.Trim());
                    d.Deactivate();
                });
                save.interactable=false;
                input.onValueChanged.AddListener(delegate(string text) {
                    save.interactable=body!=null && Valid(text) && text.Trim()!=body.Name;
                });
            });
        }
        internal static bool Valid(string text) {
            if(String.IsNullOrWhiteSpace(text) || text.Length>24) return false;
            foreach(char c in text) if(c=='<' || c=='>' || Char.IsControl(c)) return false;
            return true;
        }
        internal static void Rename(AsteroidGridEntity body,string name) {
            if(!Valid(name)) return;
            // m_name is serialized by the game. worldName is the world template ID.
            NameField.SetValue(body,name.Trim());
            var selector=WorldSelector.Instance;
            if(selector==null) return;
            foreach(string method in new[]{"RefreshToggles","RefreshToggleTooltips"})
                AccessTools.DeclaredMethod(typeof(WorldSelector),method).Invoke(selector,null);
        }
    }
}
