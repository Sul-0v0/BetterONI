using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace OxygenOptional {
    // Own only the reward step. The game's work, assignment, camera,
    // de-selection, charge state machine and recharging still run normally.
    internal static class NeuralVacillator {
        static System.Action<GeneShuffler,bool> consume;
        internal static void Install(Harmony h) {
            var reward=AccessTools.DeclaredMethod(typeof(GeneShuffler),"ApplyRandomTrait",new[]{typeof(WorkerBase)});
            if(reward==null || reward.ReturnType!=typeof(void)) throw new MissingMethodException("GeneShuffler.ApplyRandomTrait");
            var patches=Harmony.GetPatchInfo(reward);
            if(patches!=null) {
                bool canReplace=false;
                foreach(var prefix in patches.Prefixes) {
                    Type owner=prefix.PatchMethod.DeclaringType;
                    if(owner!=null && owner.FullName=="CHOOSENEURALVACILLATOR.ApplyRandomTraitPatch") {
                        ObserveChoice(h,owner,reward);
                        return;
                    }
                    if(prefix.owner!=h.Id && prefix.PatchMethod.ReturnType==typeof(bool)) canReplace=true;
                }
                if(canReplace || patches.Transpilers.Count!=0) {
                    Debug.LogWarning("[OxygenOptional] Another mod changes the vacillator reward. Leaving it in control.");
                    return;
                }
            }
            var set=AccessTools.DeclaredMethod(typeof(GeneShuffler),"SetConsumed",new[]{typeof(bool)});
            consume=(System.Action<GeneShuffler,bool>)Delegate.CreateDelegate(typeof(System.Action<GeneShuffler,bool>),set);
            h.Patch(reward,prefix:new HarmonyMethod(typeof(NeuralVacillator),"Choose"){priority=Priority.Last});
        }

        static bool Choose(GeneShuffler __instance,WorkerBase __0) {
            try {
                if(__instance==null || __0==null || __0.GetComponent<Traits>()==null) return true;
                if(__instance.IsConsumed) return false;
                NeuralDialog.Open(new Reward(__0,__instance));
                return false;
            } catch(Exception e) {
                Debug.LogWarning("[OxygenOptional] Vacillator choice unavailable, using the original reward. "+e);
                return true;
            }
        }

        internal sealed class Reward {
            internal readonly WorkerBase Worker;
            internal readonly GeneShuffler Device;
            internal readonly List<Trait> Choices=new List<Trait>();
            internal Trait Received;
            internal string Message;
            internal Reward(WorkerBase worker,GeneShuffler device) { Worker=worker; Device=device; }
            internal bool Resolved { get { return Received!=null || Message!=null; } }
            internal void Refresh() {
                if(Resolved) return;
                Choices.Clear();
                var traits=Worker==null?null:Worker.GetComponent<Traits>();
                if(traits==null || Device==null || Device.IsConsumed) {
                    Message="复制人或振荡器已不可用，未添加特质。";
                    return;
                }
                foreach(var option in TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS) {
                    if(string.IsNullOrEmpty(option.id) || traits.HasTrait(option.id)) continue;
                    var trait=Db.Get().traits.TryGet(option.id);
                    if(trait!=null && !Choices.Contains(trait)) Choices.Add(trait);
                }
                if(Choices.Count==0) Message="没有可获得的新特质，本次未消耗充能。";
            }
            internal void Grant(Trait selected) {
                // Re-check after queueing, even for a manually chosen reward.
                Refresh();
                if(Resolved) return;
                if(selected==null) selected=Choices[UnityEngine.Random.Range(0,Choices.Count)];
                else if(!Choices.Contains(selected)) return;
                var traits=Worker.GetComponent<Traits>();
                try { traits.Add(selected); }
                catch(Exception e) { Debug.LogWarning("[OxygenOptional] Vacillator trait callback: "+e); }
                if(!traits.HasTrait(selected.Id)) {
                    Message="未能添加特质，本次未消耗充能。";
                    return;
                }
                Received=selected;
                consume(Device,true);
            }
        }

        // ChooseNeuralVacillator (3381262702) grants asynchronously. Observe
        // its two callbacks only when its actual reward prefix is loaded.
        // Never call Add, SetConsumed or the third-party click handlers here.
        static FieldInfo heading;
        sealed class Snapshot {
            internal InfoDialogScreen[] Existing;
            internal int TraitCount;
        }
        static void ObserveChoice(Harmony h,Type owner,MethodInfo reward) {
            heading=AccessTools.DeclaredField(typeof(InfoDialogScreen),"header");
            if(heading==null) return;
            var before=new HarmonyMethod(typeof(NeuralVacillator),"BeforeExternal"){priority=Priority.First};
            var after=new HarmonyMethod(typeof(NeuralVacillator),"AfterExternal"){priority=Priority.Last};
            foreach(string name in new[]{"TraitSelected","RandomSelected"}) {
                var method=AccessTools.DeclaredMethod(owner,name);
                if(method==null || !method.IsStatic || method.GetParameters().Length==0 ||
                    method.GetParameters()[0].ParameterType!=typeof(WorkerBase)) continue;
                h.Patch(method,prefix:before,postfix:after);
            }
            // When the worker already has every trait the mod reports the
            // failure synchronously, without calling either button handler.
            h.Patch(reward,prefix:before,postfix:after);
            Debug.Log("[OxygenOptional] ChooseNeuralVacillator handles choices. Observing results only.");
        }
        static void BeforeExternal(WorkerBase __0,out Snapshot __state) {
            __state=null;
            try {
                if(__0==null || GameScreenManager.Instance==null) return;
                var traits=__0.GetComponent<Traits>();
                if(traits==null) return;
                __state=new Snapshot {
                    Existing=GameScreenManager.Instance.ssOverlayCanvas.GetComponentsInChildren<InfoDialogScreen>(),
                    TraitCount=traits.TraitList.Count
                };
            } catch(Exception e) { Debug.LogWarning("[OxygenOptional] Vacillator compatibility: "+e.Message); }
        }
        static void AfterExternal(WorkerBase __0,Snapshot __state) {
            if(__state==null || __0==null) return;
            try {
                var canvas=GameScreenManager.Instance.ssOverlayCanvas;
                foreach(var dialog in canvas.GetComponentsInChildren<InfoDialogScreen>()) {
                    if(!dialog.IsActive() || Array.IndexOf(__state.Existing,dialog)>=0) continue;
                    var label=heading.GetValue(dialog) as LocText;
                    if(label==null || label.text!=STRINGS.UI.GENESHUFFLERMESSAGE.HEADER.text) continue;
                    var list=__0.GetComponent<Traits>().TraitList;
                    var result=new Reward(__0,null);
                    if(list.Count>__state.TraitCount) result.Received=list[__state.TraitCount];
                    else result.Message="没有获得新的神经振荡特质。";
                    NeuralDialog.Open(result);
                    dialog.Deactivate();
                    break;
                }
            } catch(Exception e) { Debug.LogWarning("[OxygenOptional] Keeping the external result. "+e); }
        }
    }
}
