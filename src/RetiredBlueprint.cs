using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Keep the saved component types so an unfinished site can still read its
    // storage. Only our hidden under-construction prefabs get these callbacks.
    internal static class RetiredBlueprint {
        static readonly Action<KMonoBehaviour,bool> markSpawned =
            (Action<KMonoBehaviour,bool>)Delegate.CreateDelegate(typeof(Action<KMonoBehaviour,bool>),
                AccessTools.PropertySetter(typeof(KMonoBehaviour),"isSpawned"));
        static readonly FieldInfo cleared=AccessTools.Field(typeof(Constructable),"materialNeedsCleared");

        internal static void Attach(GameObject prefab) {
            var id=prefab.GetComponent<KPrefabID>();
            id.instantiateFn+=Retire;
            id.prefabSpawnFn+=AfterLoad;
        }
        static void Retire(GameObject site) {
            // KMonoBehaviour.Spawn also runs for disabled components. Do not
            // let this obsolete order reserve materials or resolve seeds as
            // elements. Storage and the other components still spawn normally.
            var order=site.GetComponent<Constructable>();
            markSpawned(order,true);
            cleared.SetValue(order,true);
        }
        static void AfterLoad(GameObject site) {
            // A saved storage may finish deserializing after its owner.
            GameScheduler.Instance.ScheduleNextGameTick("OO.RetiredBlueprint",Refund,site);
        }
        static void Refund(object data) {
            var site=data as GameObject;
            if(site==null) return;
            var storage=site.GetComponent<Storage>();
            if(storage!=null && storage.items.Count>0) storage.DropAll();
            site.DeleteObject();
        }
    }
}
