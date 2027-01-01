using System;
using System.Collections.Generic;
using HarmonyLib;

namespace OxygenOptional {
    internal static class RanchBirth {
        struct Chance {
            internal string Id;
            internal float Weight;
            internal int Permille;
        }
        static readonly Dictionary<string,List<Chance>> groups=new Dictionary<string,List<Chance>>(StringComparer.Ordinal);

        internal static void Install(Harmony h,Settings s) {
            groups.Clear();
            foreach(var o in Option.All)
                if(o.BirthTag!=null && s.Get(o)!=o.Off && !groups.ContainsKey(o.BuildingId))
                    groups.Add(o.BuildingId,new List<Chance>());
            if(groups.Count==0) return;
            bool eggs=false,songs=false;
            foreach(var o in Option.All) {
                List<Chance> group;
                if(o.BirthTag==null || !groups.TryGetValue(o.BuildingId,out group)) continue;
                group.Add(new Chance{Id=o.BirthTag,Weight=o.BirthWeight,Permille=s.GetOrStock(o)});
                if(o.BuildingId=="Moo" || o.BuildingId=="DieselMoo") songs=true;
                else eggs=true;
            }
            if(eggs) Patch(h,typeof(FertilityMonitor.Instance),typeof(FertilityMonitor.Def),"Eggs");
            if(songs) Patch(h,typeof(BeckoningMonitor.Instance),typeof(BeckoningMonitor.Def),"Songs");
        }

        // The constructors clone and normalize the definitions and subscribe to
        // native modifiers. StartSM restores saved lists afterwards. Never hook
        // deserialization, later normalization, or individual rolls.
        static void Patch(Harmony h,Type type,Type def,string method) {
            var target=AccessTools.Constructor(type,new[]{typeof(IStateMachineTarget),def});
            if(target!=null)
                h.Patch(target,postfix:new HarmonyMethod(typeof(RanchBirth),method){priority=Priority.Last});
        }
        static void Eggs(FertilityMonitor.Instance __instance) {
            Apply(__instance,__instance.def.initialBreedingWeights,__instance.breedingChances,
                x=>x.egg,x=>x.weight,(x,w)=>x.weight=w);
        }
        static void Songs(BeckoningMonitor.Instance __instance) {
            Apply(__instance,__instance.def.initialSongWeights,__instance.songChances,
                x=>x.meteorID,x=>x.weight,(x,w)=>x.weight=w);
        }

        static void Apply<T>(StateMachine.Instance instance,List<T> source,List<T> live,
            Func<T,Tag> tag,Func<T,float> weight,Action<T,float> set) where T:class {
            if(source==null || live==null || source.Count<2 || source.Count!=live.Count) return;
            var prefab=instance.gameObject.GetComponent<KPrefabID>();
            List<Chance> group;
            if(prefab==null || prefab.PrefabTag.Name==null || !groups.TryGetValue(prefab.PrefabTag.Name,out group)) return;

            // The base game keeps a zero-weight Merpip entry even without its
            // egg prefab. Never append a missing entry or assign it a chance.
            const string merpip="SquirrelAquaticEgg";
            int count=source.Count;
            int total=0;
            foreach(var choice in group) {
                if(choice.Permille<0 || choice.Permille>1000) return;
                total+=choice.Permille;
            }
            if(total!=1000) return;
            if(group.Count==count+1 && group[count].Id==merpip && group[count].Weight==0f)
                total-=group[count].Permille;
            else if(count==group.Count+1 && source[count-1]!=null && tag(source[count-1]).Name==merpip)
                count--;
            else if(group.Count!=count) return;

            // Validate the whole table before writing anything. In particular
            // the vanilla weights don't always sum to one (DieselMoo: 0.9).
            float sum=0f;
            int last=-1;
            for(int i=0;i<source.Count;i++) {
                var original=source[i];
                var copy=live[i];
                if(original==null || copy==null || ReferenceEquals(original,copy)) return;
                var id=tag(original);
                var expected=i<count ? group[i] : new Chance{Id=merpip};
                if(id.Name!=expected.Id || tag(copy)!=id || weight(original)!=expected.Weight) return;
                sum+=expected.Weight;
                if(expected.Permille==0) continue;
                if(Assets.TryGetPrefab(id)!=null) last=i;
                else if(id.Name==merpip && expected.Weight==0f) total-=expected.Permille;
                else return;
            }
            if(last<0 || !(sum>0f) || total<=0) return;
            for(int i=0;i<source.Count;i++)
                if(weight(live[i])!=weight(source[i])/sum) return;

            // Both native rolls subtract from Random.value, which can be 1.
            // Give the final positive entry the exact floating point remainder.
            float remaining=1f;
            for(int i=0;i<count;i++) {
                float value=i<last ? group[i].Permille/(float)total : i==last ? remaining : 0f;
                set(live[i],value);
                remaining-=value;
            }
        }
    }
}
