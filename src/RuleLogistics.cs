using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace OxygenOptional {
    // This component owns only the requested limit. Storage remains the physical bin.
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class OOReceptacleLimit : KMonoBehaviour, IUserControlledCapacity, ISim1000ms {
        [Serialize] float requested=-1f;
        Storage bin;
        SolidConduitConsumer inlet;
        static StatusItem blocked;
        Guid notice;
        public float MinCapacity { get { return 0f; } }
        public float MaxCapacity { get { return (bin??GetComponent<Storage>()).capacityKg; } }
        public float AmountStored { get { return (bin??GetComponent<Storage>()).MassStored(); } }
        public bool WholeValues { get { return false; } }
        public bool ControlEnabled() { return true; }
        public LocString CapacityUnits { get { return GameUtil.GetCurrentMassUnit(false); } }
        public float UserMaxCapacity {
            get { return requested<0f?MaxCapacity:Math.Min(requested,MaxCapacity); }
            set {
                if(float.IsNaN(value) || float.IsInfinity(value)) return;
                requested=value>=MaxCapacity?-1f:Math.Max(0f,value);
                if(inlet!=null) inlet.capacityKG=UserMaxCapacity;
            }
        }
        protected override void OnSpawn() {
            base.OnSpawn();
            bin=GetComponent<Storage>();
            inlet=GetComponent<SolidConduitConsumer>();
            inlet.capacityKG=UserMaxCapacity;
            Subscribe((int)GameHashes.CopySettings,CopyFrom);
        }
        void CopyFrom(object source) {
            var go=source as GameObject;
            var other=go==null?null:go.GetComponent<OOReceptacleLimit>();
            if(other!=null) UserMaxCapacity=other.UserMaxCapacity;
        }
        public void Sim1000ms(float dt) {
            if(RuleLogistics.LastPacket || inlet==null) return;
            bool waiting=false;
            if(inlet.IsConnected && UserMaxCapacity>0) {
                var flow=Game.Instance.solidConduitFlow;
                var handle=flow.GetContents(Grid.PosToCell(this)).pickupableHandle;
                if(handle.IsValid()) {
                    var item=flow.GetPickupable(handle);
                    if(item!=null) {
                        float room=UserMaxCapacity-AmountStored;
                        waiting=room>0f && item.PrimaryElement.Mass>room;
                    }
                }
            }
            if(waiting==(notice!=Guid.Empty)) return;
            var target=GetComponent<KSelectable>();
            if(!waiting) {
                target.RemoveStatusItem(notice,true);
                notice=Guid.Empty;
                return;
            }
            if(blocked==null) {
                bool en=MenuText.English;
                blocked=new StatusItem("OOReceptacleWaiting",
                    en?"Conveyor packet exceeds free space":"剩余限额放不下整包",
                    en?"The packet waits on the rail. Raise the limit or remove stored goods.":
                    "货物正在轨道上等待。请调高本台限额或取走库存。若单包大于限额，清空库存后仍需调高限额。",
                    "",StatusItem.IconType.Info,NotificationType.Neutral,false,OverlayModes.None.ID,showWorldIcon:false);
            }
            notice=target.AddStatusItem(blocked,null);
        }
    }

    internal static class RuleLogistics {
        static bool lastPacket,packetRule;
        internal static bool LastPacket { get { return lastPacket; } }
        static readonly Dictionary<string,Option> bays=new Dictionary<string,Option>();
        static Settings config;
        internal static void Install(Harmony h,Settings s) {
            config=s;
            if(s.Get("OutboxLocalLimit")==1) Entry.Attempt("receptacle limit",delegate {
                lastPacket=s.Get("OutboxLastPacket")==1;
                h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitConsumer),"ConduitUpdate"),
                    transpiler:new HarmonyMethod(typeof(RuleLogistics),"WholePacket"){priority=Priority.Last});
                if(packetRule) h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitOutboxConfig),"DoPostConfigureComplete"),
                    postfix:new HarmonyMethod(typeof(RuleLogistics),"AddLimit"){priority=Priority.Last});
            });
            if(s.Get("AutoMinerUranium")==1) Entry.Attempt("auto miner uranium",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(AutoMiner),"RefreshDiggableCell"),
                    transpiler:new HarmonyMethod(typeof(RuleLogistics),"MinerSight"){priority=Priority.Last});
                h.Patch(AccessTools.DeclaredMethod(typeof(AutoMiner),"ValidDigCell",new[]{typeof(int)}),
                    transpiler:new HarmonyMethod(typeof(RuleLogistics),"AllowUranium"){priority=Priority.Last});
            });
            bays.Clear();
            foreach(var o in Option.All) {
                if(o.IsQuality || o.Category!=Categories.Space || o.Key!=o.BuildingId+"Kg" || !s.Changed(o)) continue;
                if(bays.Count==0 && !DlcManager.IsExpansion1Active()) return;
                bays.Add(o.BuildingId,o);
            }
            if(bays.Count==0) return;
            Entry.Attempt("rocket bay capacity",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(BuildingTemplates),"ExtendBuildingToClusterCargoBay",
                    new[]{typeof(GameObject),typeof(float),typeof(List<Tag>),typeof(List<Tag>),typeof(CargoBay.CargoType)}),
                    prefix:new HarmonyMethod(typeof(RuleLogistics),"BaySize"){priority=Priority.Last});
                h.Patch(AccessTools.DeclaredMethod(typeof(CargoBayCluster),"OnSpawn"),
                    postfix:new HarmonyMethod(typeof(RuleLogistics),"ClampSavedLimit"){priority=Priority.Last});
            });
        }
        static void BaySize(GameObject __0,ref float __1) {
            var id=__0.GetComponent<KPrefabID>();
            Option option;
            if(id==null || id.PrefabTag.Name==null || !bays.TryGetValue(id.PrefabTag.Name,out option)) return;
            if(!Mathf.Approximately(__1,option.Stock)) {
                Debug.LogWarning("[OxygenOptional] Skipped changed cargo bay "+option.Key);
                return;
            }
            __1=config.Get(option);
        }
        static void ClampSavedLimit(CargoBayCluster __instance) {
            var id=__instance.GetComponent<KPrefabID>();
            Option option;
            // A disabled rule has no claim on limits stored by vanilla or other mods.
            if(id==null || id.PrefabTag.Name==null || !bays.TryGetValue(id.PrefabTag.Name,out option)) return;
            float capacity=__instance.MaxCapacity;
            if(capacity==config.Get(option) && __instance.UserMaxCapacity>capacity)
                __instance.UserMaxCapacity=capacity;
        }
        static void AddLimit(GameObject __0) {
            var consumer=__0.GetComponent<SolidConduitConsumer>();
            if(!packetRule || consumer==null || !float.IsPositiveInfinity(consumer.capacityKG) ||
               __0.GetComponent<IUserControlledCapacity>()!=null || __0.GetComponent<Storage>()==null) {
                Debug.LogWarning("[OxygenOptional] Skipped non-stock receptacle control.");
                return;
            }
            __0.AddOrGet<OOReceptacleLimit>();
        }

        // The game already checks free space and whether a whole package fits.
        // Redirect only its second comparison, the oversized-item exception.
        static float ExceptionLimit(float total,SolidConduitConsumer port) {
            if(port.GetComponent<OOReceptacleLimit>()==null) return total;
            return lastPacket?0f:float.PositiveInfinity;
        }
        static IEnumerable<CodeInstruction> WholePacket(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            int at=-1;
            var mass=AccessTools.PropertyGetter(typeof(PrimaryElement),"Mass");
            for(int i=6;i+1<code.Count;i++) {
                if(!code[i-1].Calls(mass) || !code[i].IsLdloc() ||
                   (code[i+1].opcode!=OpCodes.Ble_Un && code[i+1].opcode!=OpCodes.Ble_Un_S) ||
                   (code[i-4].opcode!=OpCodes.Ble && code[i-4].opcode!=OpCodes.Ble_S) ||
                   !code[i-6].Calls(mass)) continue;
                if(at!=-1) { at=-1; break; }
                at=i+1;
            }
            packetRule=at>=0;
            if(packetRule) code.InsertRange(at,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(RuleLogistics),"ExceptionLimit"))});
            else Debug.LogWarning("[OxygenOptional] Receptacle packet rule skipped (changed flow code).");
            return code;
        }
        // Change just the hardness operand in the miner, keeping the full native
        // cell, structure, visibility and path checks, including other mods' vetoes.
        static byte MinerHardness(Element element) {
            return element.id==SimHashes.UraniumOre && element.hardness==150?(byte)149:element.hardness;
        }
        // The miner checks hardness a second time along the ray, including
        // the target itself. Keep every intermediate cell as a possible blocker.
        static bool CanSeeOre(int x,int y,int x2,int y2,Func<int,bool> blocks,bool visible,bool invalid) {
            int target=Grid.XYToCell(x2,y2);
            if(blocks==AutoMiner.DigBlockingCB && Grid.IsValidCell(target) && !Grid.Foundation[target] &&
               Grid.Element[target].id==SimHashes.UraniumOre && Grid.Element[target].hardness==150)
                visible=true;
            return Grid.TestLineOfSight(x,y,x2,y2,blocks,visible,invalid);
        }
        static IEnumerable<CodeInstruction> MinerSight(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            var los=AccessTools.DeclaredMethod(typeof(Grid),"TestLineOfSight",
                new[]{typeof(int),typeof(int),typeof(int),typeof(int),typeof(Func<int,bool>),typeof(bool),typeof(bool)});
            var hits=code.FindAll(i=>i.Calls(los));
            if(hits.Count!=1) throw new InvalidOperationException("Changed miner visibility check");
            hits[0].operand=AccessTools.Method(typeof(RuleLogistics),"CanSeeOre");
            return code;
        }
        static IEnumerable<CodeInstruction> AllowUranium(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            int hit=-1;
            for(int i=0;i+2<code.Count;i++) {
                if(!code[i].LoadsField(AccessTools.Field(typeof(Element),"hardness")) ||
                   !code[i+1].LoadsConstant(150) ||
                   (code[i+2].opcode!=OpCodes.Blt && code[i+2].opcode!=OpCodes.Blt_S)) continue;
                if(hit!=-1) { hit=-1; break; }
                hit=i;
            }
            if(hit<0) Debug.LogWarning("[OxygenOptional] Miner rule skipped (changed hardness logic).");
            else {
                code[hit].opcode=OpCodes.Call;
                code[hit].operand=AccessTools.Method(typeof(RuleLogistics),"MinerHardness");
            }
            return code;
        }
    }
}
