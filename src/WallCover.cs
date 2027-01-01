using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Mask only the network graphics. In particular the wall never moves in
    // front of a sticker, a sleeping slug, a launch tower or the scenery.
    internal static class WallCover {
        static bool drywall,plate,glass;
        static HashedString mode;
        static readonly ObjectLayer[] layers={
            ObjectLayer.GasConduit,ObjectLayer.LiquidConduit,ObjectLayer.SolidConduit,
            ObjectLayer.Wire,ObjectLayer.LogicWire,ObjectLayer.GasConduitConnection,
            ObjectLayer.LiquidConduitConnection,ObjectLayer.SolidConduitConnection,
            ObjectLayer.WireConnectors,ObjectLayer.LogicGate
        };
        static readonly Dictionary<int,BuildingComplete> panels=new Dictionary<int,BuildingComplete>();
        static readonly Dictionary<BuildingComplete,Graphic> covered=new Dictionary<BuildingComplete,Graphic>();
        static readonly HashSet<int> rails=new HashSet<int>();
        // Each basket and packet visits this lookup. Allocate one bit per
        // world cell only when a selected panel first covers a rail. Keep
        // the sparse set for the one-off, post-deserialization visit.
        static uint[] railBits;
        static bool UnderPanel(int cell){
            return railBits!=null && (uint)cell<(uint)Grid.CellCount &&
                (railBits[cell>>5] & (1u<<(cell&31)))!=0;
        }
        static readonly Dictionary<Pickupable,Graphic> packets=new Dictionary<Pickupable,Graphic>();
        static readonly Dictionary<Pickupable,int> crossing=new Dictionary<Pickupable,int>();
        static readonly FieldInfo hasOverride=AccessTools.Field(typeof(KBatchedAnimInstanceData),"isTransformOverriden");

        // A degenerate matrix affects this draw only. The object's transform,
        // selection, animation clock, simulation and saved data remain intact.
        sealed class Graphic {
            readonly KBatchedAnimController anim;
            KBatchedAnimInstanceData owned;
            internal Graphic(Component owner){ anim=owner.GetComponent<KBatchedAnimController>(); }
            internal void Mask(bool hide){
                if(anim==null) return;
                var data=anim.GetBatchInstanceData();
                if(data==null) return;
                if(hide){
                    if((bool)hasOverride.GetValue(data)) return;
                    data.SetOverrideTransformMatrix(default(Matrix2x3));
                    owned=data;
                }else{
                    if(data!=owned) return;
                    data.ClearOverrideTransformMatrix();
                    owned=null;
                }
                anim.SetDirty();
            }
        }

        internal static void Install(Harmony h,Settings settings){
            drywall=settings.Get("WallHidesUtilities")==1;
            plate=settings.Get("PlateHidesUtilities")==1;
            glass=settings.Get("GlassHidesUtilities")==1;
            Entry.Attempt("wall utility visibility",delegate{
                if(hasOverride==null) throw new System.MissingFieldException("KBatchedAnimInstanceData.isTransformOverriden");
                Post(h,typeof(OverlayScreen),"OnSpawn","Watch");
                Post(h,typeof(Game),"OnDestroy","Reset");
                Post(h,typeof(BuildingComplete),"OnSpawn","Built");
                Post(h,typeof(BuildingComplete),"OnCleanUp","Removed");
                Post(h,typeof(SolidConduitFlow),"ClearOverlayVisualization","Released");
                Post(h,typeof(SolidConduitFlow.Conduit),"SetContents","Loaded");
                Post(h,typeof(SolidConduitFlow),"AddToGrid","Moving");
                Post(h,typeof(SolidConduitFlow),"RenderEveryTick","Moved");
                var mesh=AccessTools.Inner(typeof(SolidConduitFlowVisualizer),"ConduitFlowMesh");
                h.Patch(AccessTools.DeclaredMethod(mesh,"AddQuad"),prefix:new HarmonyMethod(typeof(WallCover),"DrawBasket"));
            });
        }
        static void Post(Harmony h,System.Type type,string name,string method){
            h.Patch(AccessTools.DeclaredMethod(type,name),postfix:new HarmonyMethod(typeof(WallCover),method));
        }
        static void Reset(){
            panels.Clear(); covered.Clear(); rails.Clear(); railBits=null; crossing.Clear(); packets.Clear();
            mode=OverlayModes.None.ID;
        }
        static void Watch(OverlayScreen __instance){
            __instance.OnOverlayChanged-=ChangeMode;
            __instance.OnOverlayChanged+=ChangeMode;
            mode=__instance.GetMode();
            if(Game.Instance!=null) Game.Instance.OnSpawnComplete+=AfterLoad;
        }
        static void AfterLoad(){
            foreach(var pair in covered) if(pair.Key!=null) pair.Value.Mask(mode!=pair.Key.Def.ViewMode);
            foreach(int cell in rails) RefreshPacket(cell);
        }
        static void ChangeMode(HashedString next){
            if(mode==next) return;
            var last=mode;
            mode=next;
            foreach(var pair in covered){
                if(pair.Key==null) continue;
                var overlay=pair.Key.Def.ViewMode;
                if(overlay==next || overlay==last) pair.Value.Mask(overlay!=next);
            }
            if(last==OverlayModes.SolidConveyor.ID || next==OverlayModes.SolidConveyor.ID)
                foreach(var pair in packets) pair.Value.Mask(next!=OverlayModes.SolidConveyor.ID);
        }
        static bool Chosen(string id){
            return (drywall && id==ExteriorWallConfig.ID) || (plate && id==ThermalBlockConfig.ID) ||
                (glass && id==GlassExteriorWallConfig.ID);
        }
        static void Built(BuildingComplete __instance){
            var def=__instance.Def;
            if(def==null) return;
            if(def.ObjectLayer==ObjectLayer.Backwall && Chosen(def.PrefabID)){
                int cell=Grid.PosToCell(__instance);
                if(!Grid.IsValidCell(cell)) return;
                panels[cell]=__instance;
                Recheck(cell);
            }else if(panels.Count>0 && System.Array.IndexOf(layers,def.ObjectLayer)>=0)
                UpdatePart(__instance);
        }
        static void Removed(BuildingComplete __instance){
            if(panels.Count==0 || __instance==null || __instance.Def==null) return;
            if(__instance.Def.ObjectLayer==ObjectLayer.Backwall){
                int cell=Grid.PosToCell(__instance);
                BuildingComplete panel;
                if(!panels.TryGetValue(cell,out panel) || panel!=__instance) return;
                panels.Remove(cell);
                Recheck(cell);
            }else if(covered.ContainsKey(__instance)) Uncover(__instance);
        }
        // Both construction orders, replacements and deconstruction only
        // revisit the affected cell. Partial bridges must retain their ends.
        static void Recheck(int cell){
            foreach(var layer in layers){
                var go=Grid.Objects[cell,(int)layer];
                if(go==null) continue;
                var part=go.GetComponent<BuildingComplete>();
                if(part!=null && part.Def!=null && part.Def.ObjectLayer==layer) UpdatePart(part);
            }
        }
        static void UpdatePart(BuildingComplete part){
            var cells=part.PlacementCells;
            if(cells==null || cells.Length==0) return;
            if(part.Def.ObjectLayer==ObjectLayer.SolidConduitConnection){
                var bridge=part.GetComponent<SolidConduitBridge>();
                if(bridge!=null){
                    bridge.OnMassTransfer-=Bridged;
                    foreach(int cell in cells) if(panels.ContainsKey(cell)){
                        bridge.OnMassTransfer+=Bridged;
                        break;
                    }
                }
            }
            foreach(int cell in cells) if(!panels.ContainsKey(cell)){ Uncover(part); return; }
            Graphic graphic;
            if(!covered.TryGetValue(part,out graphic)){
                graphic=new Graphic(part);
                covered.Add(part,graphic);
            }
            graphic.Mask(mode!=part.Def.ViewMode);
            if(part.Def.ObjectLayer==ObjectLayer.SolidConduit && rails.Add(cells[0])){
                int cell=cells[0];
                if(railBits==null) railBits=new uint[(Grid.CellCount+31)>>5];
                railBits[cell>>5]|=1u<<(cell&31);
                RefreshPacket(cell);
            }
        }
        static void Uncover(BuildingComplete part){
            Graphic graphic;
            if(!covered.TryGetValue(part,out graphic)) return;
            graphic.Mask(false);
            covered.Remove(part);
            if(part.Def.ObjectLayer==ObjectLayer.SolidConduit){
                int cell=Grid.PosToCell(part);
                if(rails.Remove(cell)){
                    railBits[cell>>5]&=~(1u<<(cell&31));
                    if(rails.Count==0) railBits=null;
                    RefreshPacket(cell);
                }
            }
        }
        static void RefreshPacket(int cell){
            var flow=Game.Instance==null?null:Game.Instance.solidConduitFlow;
            if(flow==null || !Grid.IsValidCell(cell)) return;
            var item=flow.GetPickupable(flow.GetContents(cell).pickupableHandle);
            if(item!=null) AtCell(item,cell);
        }
        static void AtCell(Pickupable item,int cell){
            if(!UnderPanel(cell)){ Reveal(item); return; }
            Graphic graphic;
            if(!packets.TryGetValue(item,out graphic)){
                graphic=new Graphic(item);
                packets.Add(item,graphic);
            }
            graphic.Mask(mode!=OverlayModes.SolidConveyor.ID);
        }
        static void Reveal(Pickupable item){
            Graphic graphic;
            if(!packets.TryGetValue(item,out graphic)) return;
            graphic.Mask(false);
            packets.Remove(item);
        }
        // The game clears the overlay on extraction and resets the matrix
        // when placing cargo. Leave Add/RemovePickupable to the game so an
        // accelerated bridge can transfer a full packet in a single step.
        static void Released(KBatchedAnimController __0){
            if((packets.Count==0 && crossing.Count==0) || __0==null) return;
            var item=__0.GetComponent<Pickupable>();
            if(item==null) return;
            crossing.Remove(item);
            Reveal(item);
        }
        static void Loaded(SolidConduitFlow.Conduit __instance,SolidConduitFlow __0,SolidConduitFlow.ConduitContents __1){
            if(railBits==null || !__1.pickupableHandle.IsValid()) return;
            int cell=__instance.GetCell(__0);
            if(UnderPanel(cell)) RefreshPacket(cell);
        }
        // Some bridges bypass storage entirely. The native transfer event
        // reports the packet at its destination, including split deliveries.
        static void Bridged(SimHashes element,float mass,float temperature,byte disease,int count,Pickupable item){
            if(mass<=0f || item==null) return;
            crossing.Remove(item);
            AtCell(item,Grid.PosToCell(item));
        }
        // The basket is a separate quad. Its position is in cell coordinates
        // before the renderer adds the half-cell offset to the whole mesh.
        static bool DrawBasket(Vector2 __0){
            if(rails.Count==0 || mode==OverlayModes.SolidConveyor.ID) return true;
            return !UnderPanel(Grid.XYToCell((int)(__0.x+.5f),(int)(__0.y+.5f)));
        }
        // Movement is interpolated by the game. Only watch packets crossing
        // the edge of a covered run, and switch when their centre enters the
        // other cell. No search of the rail grid on render or simulation ticks.
        static void Moving(SolidConduitFlow __instance,int __0,SolidConduitFlow.ConduitContents __1){
            if(rails.Count==0) return;
            bool next=UnderPanel(__0);
            if(!next && packets.Count==0 && crossing.Count==0) return;
            var item=__instance.GetPickupable(__1.pickupableHandle);
            if(item==null) return;
            if(next!=packets.ContainsKey(item)) crossing[item]=__0;
            else if(crossing.Count!=0) crossing.Remove(item);
        }
        static void Moved(SolidConduitFlow __instance){
            if(crossing.Count==0 || __instance.ContinuousLerpPercent<.5f) return;
            foreach(var pair in crossing) if(pair.Key!=null) AtCell(pair.Key,pair.Value);
            crossing.Clear();
        }
    }
}
