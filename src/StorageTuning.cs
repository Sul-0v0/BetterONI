using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class StorageTuning {
        // DoPostConfigureComplete runs after both the template and the finished
        // building have been configured. Never write UserMaxCapacity on a save.
        static readonly string[] keys={
            "GasReservoirKg", "StorageLockerKg", "StorageLockerSmartKg", "RefrigeratorKg",
            "RationBoxKg", "CreatureFeederKg", "SolidConduitInboxKg", "SolidConduitOutboxKg"
        };
        sealed class Change {
            internal Option Option;
            internal int Kg;
        }
        static readonly Dictionary<Type,Change> enabled=new Dictionary<Type,Change>();

        internal static void Install(Harmony harmony,Settings settings) {
            enabled.Clear();
            foreach(string key in keys) {
                try {
                    Option option=Option.ByKey(key);
                    int kg=settings.Get(option);
                    if(kg<=option.Stock || kg>option.Max) continue;
                    Type owner=typeof(IBuildingConfig).Assembly.GetType(option.BuildingId+"Config",true);
                    const string method="DoPostConfigureComplete";
                    var target=AccessTools.DeclaredMethod(owner,method,new[]{typeof(GameObject)});
                    if(!typeof(IBuildingConfig).IsAssignableFrom(owner) || target==null || target.IsStatic ||
                       target.IsAbstract || target.ReturnType!=typeof(void))
                        throw new MissingMethodException(owner.Name,method);
                    harmony.Patch(target,postfix:new HarmonyMethod(typeof(StorageTuning),"AfterComplete"){priority=Priority.Last});
                    enabled.Add(owner,new Change { Option=option, Kg=kg });
                } catch(Exception e) { Skip(key,e.Message); }
            }
        }

        static void AfterComplete(IBuildingConfig __instance,GameObject __0) {
            Change change;
            if(__instance==null || !enabled.TryGetValue(__instance.GetType(),out change)) return;
            try {
                if(!Apply(__0,change))
                    Skip(change.Option.Key,"unexpected prefab, storage or input capacity");
            } catch(Exception e) { Skip(change.Option.Key,e.Message); }
        }

        static T Single<T>(GameObject go) where T:Component {
            var all=go.GetComponents<T>();
            return all.Length==1 ? all[0] : null;
        }

        static bool Apply(GameObject go,Change change) {
            if(go==null) return false;
            var identity=go.GetComponent<KPrefabID>();
            var option=change.Option;
            if(identity==null || identity.PrefabTag.Name!=option.BuildingId) return false;
            var storage=Single<Storage>(go);
            if(storage==null || storage.capacityKg!=option.Stock) return false;
            if(option.Key=="GasReservoirKg") {
                var port=Single<ConduitConsumer>(go);
                if(port==null || port.conduitType!=ConduitType.Gas || port.capacityKG!=option.Stock) return false;
                port.capacityKG=change.Kg;
            } else if(option.Key=="SolidConduitOutboxKg") {
                // This consumer uses min(storage, port). The stock port has no limit.
                var port=Single<SolidConduitConsumer>(go);
                if(port==null || !float.IsPositiveInfinity(port.capacityKG)) return false;
            }
            storage.capacityKg=change.Kg;
            return true;
        }

        static void Skip(string key,string reason) {
            Debug.LogWarning("[OxygenOptional] Skipped "+key+" ("+reason+").");
        }
    }
}
