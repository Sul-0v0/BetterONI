using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class SpaceQuality {
        static void AddMemory(GameObject __result) {
            if(__result!=null) __result.AddOrGet<SpaceBedMemory>();
        }
        static SpaceBedMemory Memory(MinionIdentity identity) {
            if(identity==null || identity.assignableProxy==null) return null;
            var proxy=identity.assignableProxy.Get();
            return proxy==null?null:proxy.GetComponent<SpaceBedMemory>();
        }
        static void Leaving(MinionIdentity __0,int __1,int __2) {
            if(__1==__2) return;
            var memory=Memory(__0);
            if(memory!=null) memory.Leave(__2);
        }
        static void Arriving(MinionIdentity __0,int __1,int __2) {
            if(__1==__2) return;
            var memory=Memory(__0);
            if(memory!=null) memory.Arrive(__0,__1);
        }
        static void ManualBed(AssignableSideScreen __instance,IAssignableIdentity __0) {
            var bed=__instance.targetAssignable;
            if(bed==null || bed.slot!=Db.Get().AssignableSlots.Bed || __0==null || !bed.IsAssignedTo(__0)) return;
            var owner=__0.GetSoleOwner();
            if(owner==null) return;
            var memory=owner.GetComponent<SpaceBedMemory>();
            if(memory!=null) memory.Forget(bed.GetMyWorldId());
        }
    }

    // The assignables proxy persists across storage/flight transitions; a name or cell does not
    // identify a bed, especially after construction on the same tile.
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SpaceBedMemory : KMonoBehaviour {
        [Serialize] Dictionary<int,Ref<Assignable>> saved=new Dictionary<int,Ref<Assignable>>();
        int generation;
        internal void Forget(int world) { ++generation; saved.Remove(world); }
        internal void Leave(int from) {
            ++generation;
            var owner=GetComponent<Ownables>();
            if(owner==null) return;
            var bed=owner.GetAssignable(Db.Get().AssignableSlots.Bed);
            if(bed==null || bed.GetMyWorldId()!=from || bed.GetComponent<Sleepable>()==null) return;
            saved[from]=new Ref<Assignable>(bed);
        }
        internal void Arrive(MinionIdentity identity,int to) {
            Ref<Assignable> address;
            if(!saved.TryGetValue(to,out address) || GameScheduler.Instance==null) return;
            // A single delayed check per transition. Never reassign on a simulation tick.
            int token=++generation;
            GameScheduler.Instance.Schedule("OO-ReturnBed",.7f,delegate {
                if(this!=null && identity!=null && token==generation && identity.GetMyWorldId()==to)
                    Restore(identity,to);
            });
        }
        internal bool Restore(MinionIdentity identity,int to) {
            Ref<Assignable> address;
            if(!saved.TryGetValue(to,out address)) return false;
            saved.Remove(to);
            var bed=address.Get();
            var owner=GetComponent<Ownables>();
            var proxy=GetComponent<MinionAssignablesProxy>();
            var slot=Db.Get().AssignableSlots.Bed;
            if(bed==null || identity==null || identity.GetMyWorldId()!=to || owner==null || proxy==null ||
               proxy.GetTargetGameObject()!=identity.gameObject || owner.GetAssignable(slot)!=null ||
               bed.slot!=slot || !bed.gameObject.activeInHierarchy || bed.GetMyWorldId()!=to ||
               bed.IsAssigned() || !bed.CanBeAssigned || !bed.CanAutoAssignTo(proxy) ||
               bed.GetComponent<Sleepable>()==null) return false;
            var op=bed.GetComponent<Operational>();
            var removal=bed.GetComponent<Deconstructable>();
            var nav=identity.GetComponent<Navigator>();
            if((op!=null && !op.IsOperational) || (removal!=null && removal.IsMarkedForDeconstruction()) ||
                nav==null || bed.GetNavigationCost(nav)<0) return false;
            bed.Assign(proxy);
            return bed.IsAssignedTo(proxy);
        }
    }
}
