using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ColonyLogistics {
        static bool deferCounts;
        internal static void Install(Harmony h,Settings s) {
            if(s.Get("CritterSpecies")==1) Entry.Attempt("CritterSpecies",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(LogicCritterCountSensor),"Sim200ms"),
                    transpiler:new HarmonyMethod(typeof(ColonyLogistics),"FilterCounts"){priority=Priority.Last});
                if(deferCounts) return;
                h.Patch(AccessTools.DeclaredMethod(typeof(TreeFilterable),"RefreshStatusItems"),
                    prefix:new HarmonyMethod(typeof(ColonyLogistics),"StorageWarnings"));
                h.Patch(AccessTools.PropertyGetter(typeof(TreeFilterableSideScreen),"IsStorage"),
                    postfix:new HarmonyMethod(typeof(ColonyLogistics),"StorageAmounts"));
                h.Patch(AccessTools.DeclaredMethod(typeof(TreeFilterableSideScreen),"AddRow"),
                    postfix:new HarmonyMethod(typeof(ColonyLogistics),"SensorRow"));
                h.Patch(AccessTools.DeclaredMethod(typeof(TreeFilterableSideScreen),"OnDiscover"),
                    prefix:new HarmonyMethod(typeof(ColonyLogistics),"RefreshSpecies"),
                    postfix:new HarmonyMethod(typeof(ColonyLogistics),"ExpandSpecies"));
                Prefab(h,typeof(LogicCritterCountSensorConfig),"AddSpecies",Priority.Last);
            });
            if(s.Get("LoaderRedStop")==1) Entry.Attempt("LoaderRedStop",delegate {
                Prefab(h,typeof(SolidConduitInboxConfig),"AddLoader");
                h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitInboxConfig),"CreateBuildingDef"),
                    postfix:new HarmonyMethod(typeof(ColonyLogistics),"RedPort"));
            });
            if(!DlcManager.IsExpansion1Active()) return;
            if(s.Get("RailGunReturn")==1) Entry.Attempt("RailGunReturn",delegate {
                Prefab(h,typeof(RailGunConfig),"AddGun");
            });
            if(s.Get("CargoReasons")==1) Entry.Attempt("CargoReasons",delegate {
                foreach(Type config in new[]{typeof(LaunchPadConfig),typeof(ModularLaunchpadPortLiquidConfig),
                    typeof(ModularLaunchpadPortGasConfig),typeof(ModularLaunchpadPortSolidConfig),
                    typeof(ModularLaunchpadPortLiquidUnloaderConfig),typeof(ModularLaunchpadPortGasUnloaderConfig),
                    typeof(ModularLaunchpadPortSolidUnloaderConfig)}) Prefab(h,config,"AddReport");
                h.Patch(AccessTools.DeclaredMethod(typeof(CargoBayCluster),"OnSpawn"),
                    postfix:new HarmonyMethod(typeof(ColonyLogistics),"BayMenu"));
            });
        }
        static void Prefab(Harmony h,Type type,string hook,int priority=Priority.Normal) {
            var source=AccessTools.DeclaredMethod(type,"DoPostConfigureComplete");
            if(source==null) throw new MissingMethodException(type.FullName,"DoPostConfigureComplete");
            h.Patch(source,postfix:new HarmonyMethod(typeof(ColonyLogistics),hook){priority=priority});
        }
        static void AddSpecies(GameObject __0) { if(!deferCounts) OOCountSpecies.Configure(__0); }
        // The sensor uses the critter picker only. No empty-bin warning or kg per row.
        static bool StorageWarnings(TreeFilterable __instance) {
            return !(__instance.GetFilterStorage() is OOSensorFilterStorage);
        }
        static void StorageAmounts(Storage ___storage,ref bool __result) {
            if(___storage is OOSensorFilterStorage) __result=false;
        }
        // Storage normally excludes eggs from its master checkbox. A sensor's
        // master checkbox must include every row, without changing any bin.
        static void SensorRow(Storage ___storage,TreeFilterableSideScreenRow __result) {
            if(___storage is OOSensorFilterStorage && __result!=null) __result.standardCommodity=true;
        }
        // OnDiscover calls SetTarget, but stock AddRow reuses the first list of
        // children for each category. Recycle only this sensor's rows so even
        // two discoveries in one frame are included in the next master click.
        static void RefreshSpecies(Tag __0,Storage ___storage,Dictionary<Tag,TreeFilterableSideScreenRow> ___tagRowMap,
                UIPool<TreeFilterableSideScreenRow> ___rowPool,TreeFilterableSideScreen __instance,out List<Tag> __state) {
            __state=null;
            if(!(___storage is OOSensorFilterStorage) || !___tagRowMap.ContainsKey(__0)) return;
            __state=new List<Tag>();
            foreach(var row in ___tagRowMap) if(row.Value.ArrowExpanded) __state.Add(row.Key);
            ___rowPool.ClearAll();
            __instance.elementPool.ClearAll();
            ___tagRowMap.Clear();
        }
        static void ExpandSpecies(Dictionary<Tag,TreeFilterableSideScreenRow> ___tagRowMap,List<Tag> __state) {
            if(__state==null) return;
            foreach(var row in ___tagRowMap) row.Value.SetArrowToggleState(__state.Contains(row.Key));
        }
        static void AddLoader(GameObject __0) { __0.AddOrGet<OOLoaderGate>(); }
        static void AddGun(GameObject __0) { __0.AddOrGet<OOGunReturn>(); }
        static void AddReport(GameObject __0) { __0.AddOrGet<OOCargoReport>(); }
        static void BayMenu(CargoBayCluster __instance) {
            __instance.Subscribe((int)GameHashes.RefreshUserMenu,delegate(object data) {
                if(__instance==null || __instance.storageType==CargoBay.CargoType.Entities) return;
                var module=__instance.GetComponent<RocketModuleCluster>();
                if(module!=null && module.CraftInterface!=null && module.CraftInterface.CurrentPad!=null)
                    OOCargoReport.Button(__instance);
            });
        }

        // Harmony can rebuild this chain when another mod loads. Validate both
        // sites before changing either instruction or moving its branch labels.
        static int[] FindCounts(List<CodeInstruction> code) {
            var getCount=AccessTools.PropertyGetter(typeof(List<KPrefabID>),"Count");
            var animals=AccessTools.Field(typeof(CavityInfo),"creatures");
            var eggs=AccessTools.Field(typeof(CavityInfo),"eggs");
            if(getCount==null || animals==null || eggs==null) return null;
            int mask=0,first=0,second=0;
            for(int i=1;i<code.Count;i++) {
                if(!code[i].Calls(getCount)) continue;
                int bit=code[i-1].LoadsField(animals)?1:code[i-1].LoadsField(eggs)?2:0;
                if(bit==0) continue;
                if((mask&bit)!=0 || code[i].blocks.Count>0) return null;
                if(mask==0) first=i; else second=i;
                mask|=bit;
            }
            return mask==3?new[]{second,first}:null;
        }
        // Change only the two room-list reads. The stock egg/animal switches,
        // threshold comparison, signal, animations and missing-room handling run once.
        static IEnumerable<CodeInstruction> FilterCounts(IEnumerable<CodeInstruction> input) {
            var code=new List<CodeInstruction>(input);
            var sites=FindCounts(code);
            if(sites==null) {
                if(!deferCounts) Debug.LogWarning("[OxygenOptional] Critter room counts changed. Keeping existing sensor behavior.");
                deferCounts=true;
                return code;
            }
            deferCounts=false;
            var count=AccessTools.DeclaredMethod(typeof(ColonyLogistics),"CountForSensor");
            foreach(int i in sites) {
                var replacement=new CodeInstruction(code[i]){opcode=OpCodes.Call,operand=count};
                code[i]=replacement;
                code.Insert(i,new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(replacement));
            }
            return code;
        }
        static int CountForSensor(List<KPrefabID> entries,LogicCritterCountSensor sensor) {
            return OOCountSpecies.Read(entries,sensor);
        }
        static void RedPort(BuildingDef __result) {
            var ports=__result.LogicInputPorts;
            if(ports==null) return;
            for(int i=0;i<ports.Count;i++) {
                var port=ports[i];
                if(port.id!=LogicOperationalController.PORT_ID) continue;
                port.inactiveDescription+="\n停止向轨道发货，也不接收机械臂和复制人的送货。仓内物资保留。";
                ports[i]=port;
            }
        }
    }

    // FilteredStorage listens for FunctionalChanged: cancel all outstanding
    // FetchOrders on red, then rebuild from current filters and remaining capacity.
    // Do not promote power or other operational requirements to functional flags.
    public sealed class OOLoaderGate : KMonoBehaviour {
        static readonly Operational.Flag Receive=new Operational.Flag("OxygenOptional.LoaderReceive",
            Operational.Flag.Type.Functional);
        Operational operation;
        protected override void OnSpawn() {
            base.OnSpawn();
            operation=GetComponent<Operational>();
            if(operation==null || GetComponent<SolidConduitInbox>()==null) return;
            Subscribe((int)GameHashes.OperationalFlagChanged,OnFlag);
            Sync();
        }
        void OnFlag(object flag) {
            if(ReferenceEquals(flag,LogicOperationalController.LogicOperationalFlag)) Sync();
        }
        void Sync() {
            // LogicOperationalController uses 1 when disconnected. A flag
            // not yet initialized during spawning is not a red signal either.
            bool green;
            bool receive=!operation.Flags.TryGetValue(LogicOperationalController.LogicOperationalFlag,out green) || green;
            bool old;
            if(operation.Flags.TryGetValue(Receive,out old)?old!=receive:!receive)
                operation.SetFlag(Receive,receive);
        }
    }
}
