using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using KSerialization;

namespace OxygenOptional {
    internal static partial class ViewQuality {
        static HarmonyMethod Hook(string name){return new HarmonyMethod(typeof(ViewQuality),name);}
        internal static void Install(Harmony h,Settings s) {
            if(s.Get("HighPressure")==1) Entry.Attempt("high pressure",delegate{
                h.Patch(AccessTools.Method(typeof(LogicPressureSensorGasConfig),"DoPostConfigureComplete"),postfix:Hook("Pressure"));
                h.Patch(AccessTools.PropertyGetter(typeof(LogicPressureSensor),"GetRanges"),postfix:Hook("Ranges"));
            });
            if(s.Get("ParticleInjury")==1)Entry.Attempt("particle injuries",delegate{
                h.Patch(AccessTools.Method(typeof(HighEnergyParticle),"Collide"),prefix:Hook("ParticleImpact"));
                h.Patch(AccessTools.Method(typeof(Health),"Damage",new[]{typeof(float)}),prefix:Hook("BeforeDamage"));
            });
            night=s.Get("NightLightPercent");
            if(night>0)Entry.Attempt("night tint",delegate{
                h.Patch(AccessTools.Method(typeof(TimeOfDay),"UpdateVisuals"),transpiler:Hook("Visuals"));
            });
            glare=s.Get("LampGlarePercent");
            if(glare>0)Entry.Attempt("lamp glare",delegate{
                h.Patch(AccessTools.DeclaredMethod(typeof(OverlayScreen),"OnSpawn"),postfix:Hook("WatchLights"));
            });
            RegisterViews(h,s);
        }

        // The gas side screen operates in grams. Keep the original conversion
        // and fine adjustments, and reserve the first 70% for its old range.
        static void Pressure(GameObject __0) {
            var sensor=__0.GetComponent<LogicPressureSensor>();
            if(sensor!=null && sensor.desiredState==Element.State.Gas && sensor.rangeMax==20f)sensor.rangeMax=1000f;
        }
        static void Ranges(LogicPressureSensor __instance,ref NonLinearSlider.Range[] __result){
            if(__instance.desiredState==Element.State.Gas && __instance.rangeMax==1000f && __instance.rangeMin==0f &&
                __instance.GetComponent<KPrefabID>().PrefabTag==LogicPressureSensorGasConfig.ID)
                __result=new[]{new NonLinearSlider.Range(70f,20f),new NonLinearSlider.Range(15f,100f),new NonLinearSlider.Range(15f,1000f)};
        }
        static IEnumerable<CodeInstruction> ReplaceCalls(IEnumerable<CodeInstruction> source,MethodInfo original,string replacement,int expected){
            var list=new List<CodeInstruction>(source);
            if(original==null || list.FindAll(i=>i.Calls(original)).Count!=expected)
                throw new MissingMethodException("Unexpected game code for "+replacement);
            foreach(var i in list)if(i.Calls(original)){
                i.opcode=System.Reflection.Emit.OpCodes.Call;
                i.operand=AccessTools.Method(typeof(ViewQuality),replacement);
            }
            return list;
        }
        // CheckCollision is optimized by Moono. Klei calls Damage, then Collide(Minion)
        // synchronously on the same cell. Observe the result without rewriting either call.
        sealed class DamageSample {
            internal int frame;
            internal float before;
        }
        static readonly ConditionalWeakTable<Health,DamageSample> damageSamples=new ConditionalWeakTable<Health,DamageSample>();
        static void BeforeDamage(Health __instance) {
            if(__instance.GetComponent<MinionIdentity>()==null)return;
            var sample=damageSamples.GetOrCreateValue(__instance);
            sample.frame=Time.frameCount;
            sample.before=__instance.hitPoints;
        }
        static void ParticleImpact(HighEnergyParticle __instance,HighEnergyParticle.CollisionType __0) {
            if(__0!=HighEnergyParticle.CollisionType.Minion)return;
            int cell=Grid.PosToCell(__instance.transform.position);
            if(!Grid.IsValidCell(cell))return;
            var victim=Grid.Objects[cell,(int)ObjectLayer.Minion];
            if(victim==null)return;
            var target=victim.GetComponent<Health>();
            DamageSample sample;
            if(target==null || !damageSamples.TryGetValue(target,out sample) || sample.frame!=Time.frameCount)return;
            sample.frame=-1;
            if(target.hitPoints>=sample.before)return;
            var notifier=target.GetComponent<Notifier>();
            if(notifier==null)return;
            var stamp=target.gameObject.AddOrGet<ParticleNotice>();
            if(Time.unscaledTime-stamp.last<8f)return;
            stamp.last=Time.unscaledTime;
            var who=target.GetComponent<KSelectable>();
            var notice=new Notification("高能粒子击伤了"+(who!=null?who.GetName():"复制人"),NotificationType.BadMinor,
                expires:true,click_focus:target.transform,clear_on_click:true);
            notifier.Add(notice);
        }
        static int night,glare;
        static bool NormalView(){
            return OverlayScreen.Instance!=null && OverlayScreen.Instance.GetMode()==OverlayModes.None.ID;
        }
        static IEnumerable<CodeInstruction> Visuals(IEnumerable<CodeInstruction> instructions) {
            return ReplaceCalls(instructions,AccessTools.Method(typeof(Shader),"SetGlobalVector",new[]{typeof(string),typeof(Vector4)}),"NightVector",1);
        }
        internal static void NightVector(string key,Vector4 value) {
            if(key=="_TimeOfDay" && NormalView())value.x*=1f-night*.01f;
            Shader.SetGlobalVector(key,value);
        }
        // Klei multiplies only the RGB channels of _ColorRange by IntensityAnimation.
        // Leave the snapshot renderer, facade colors and simulation emitters alone.
        static readonly Dictionary<Light2D,float> dimmed=new Dictionary<Light2D,float>();
        static void WatchLights(OverlayScreen __instance){
            Components.Light2Ds.OnAdd-=LampAdded;
            Components.Light2Ds.OnRemove-=RestoreLamp;
            Components.Light2Ds.OnAdd+=LampAdded;
            Components.Light2Ds.OnRemove+=RestoreLamp;
            __instance.OnOverlayChanged-=LampOverlay;
            __instance.OnOverlayChanged+=LampOverlay;
            LampOverlay(__instance.GetMode());
        }
        static void LampAdded(Light2D lamp){
            if(NormalView())DimLamp(lamp);
        }
        static void DimLamp(Light2D lamp){
            if(lamp==null || dimmed.ContainsKey(lamp) || lamp.GetComponent<BuildingComplete>()==null)return;
            dimmed.Add(lamp,lamp.IntensityAnimation);
            lamp.IntensityAnimation*=1f-glare*.01f;
        }
        static void RestoreLamp(Light2D lamp){
            float original;
            if(!dimmed.TryGetValue(lamp,out original))return;
            dimmed.Remove(lamp);
            // Don't overwrite another mod's subsequent change.
            if(lamp!=null && lamp.IntensityAnimation==original*(1f-glare*.01f))
                lamp.IntensityAnimation=original;
        }
        static void LampOverlay(HashedString mode){
            if(mode==OverlayModes.None.ID){
                foreach(var lamp in Components.Light2Ds.Items)DimLamp(lamp);
            }else if(dimmed.Count!=0){
                foreach(var lamp in Components.Light2Ds.Items)RestoreLamp(lamp);
            }
        }

    }
    public sealed class ParticleNotice : MonoBehaviour {internal float last=-100f;}
}
