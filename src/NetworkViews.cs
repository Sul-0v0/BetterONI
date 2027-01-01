using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ViewQuality {
        static SolidConduitFlow activeRail;
        static int railWorld=-1;
        static bool changed,paletteSet;
        static Color32 arrow,stripe,error;
        static ToolParameterMenu.ToggleData railToggle;
        const uint FlowMask=4095u;
        struct RailBits {
            internal GameObject owner;
            internal KBatchedAnimController anim;
            internal uint original,written;
        }
        static readonly Dictionary<int,RailBits> previous=new Dictionary<int,RailBits>();
        static readonly List<int> retired=new List<int>();
        static readonly HashSet<FlowUtilityNetwork> visited=new HashSet<FlowUtilityNetwork>();
        static readonly HashSet<int> sinks=new HashSet<int>();

        static void RegisterViews(Harmony h,Settings s){
            if(s.Get("RailCargoVisibility")==1) RailCargoVisibility.Install(h);
            if(s.Get("RailDirection")!=1) return;
            Entry.Attempt("rail direction",delegate{
                var mode=typeof(OverlayModes.SolidConveyor);
                h.Patch(AccessTools.DeclaredMethod(typeof(OverlayLegend),"SetLegend",new[]{typeof(OverlayModes.Mode),typeof(bool)}),
                    prefix:new HarmonyMethod(typeof(ViewQuality),"RailLegend"){priority=Priority.Last});
                h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitConfig),"DoPostConfigureComplete"),postfix:Hook("RailMaterial"));
                h.Patch(AccessTools.DeclaredMethod(mode,"Update"),postfix:Hook("UpdateRails"));
                h.Patch(AccessTools.DeclaredMethod(mode,"Disable"),prefix:Hook("EndRail"));
            });
        }
        static void RailLegend(OverlayModes.Mode __0,List<OverlayLegend.OverlayInfo> ___overlayInfoList,bool __runOriginal){
            if(!__runOriginal || !(__0 is OverlayModes.SolidConveyor) || ___overlayInfoList==null) return;
            // A pre-existing flow filter belongs to another renderer. Leave
            // both its legend and its shader parameters under its control.
            string flow=ToolParameterMenu.FILTERLAYERS.CONDUITFLOW;
            if(__0.legendFilters!=null) foreach(var filter in __0.legendFilters)
                if(filter!=null && filter.name==flow && filter!=railToggle) return;
            // Only the generated legend populates a ToolParameterMenu. Retain
            // the stock conveyor input/output entries and diagrams.
            var info=___overlayInfoList.Find(i=>i!=null && i.mode==OverlayModes.SolidConveyor.ID);
            if(info==null){
                info=new OverlayLegend.OverlayInfo{mode=OverlayModes.SolidConveyor.ID,
                    name=STRINGS.UI.OVERLAYS.CONVEYOR.NAME,diagrams=new List<GameObject>()};
                ___overlayInfoList.Add(info);
            }
            info.isProgrammaticallyPopulated=true;
            if(railToggle!=null && __0.legendFilters!=null && System.Array.IndexOf(__0.legendFilters,railToggle)>=0) return;
            var filters=__0.legendFilters==null?new List<ToolParameterMenu.ToggleData>():new List<ToolParameterMenu.ToggleData>(__0.legendFilters);
            if(filters.Count==0) filters.Add(new ToolParameterMenu.ToggleData(
                ToolParameterMenu.FILTERLAYERS.CONDUITS,ToolParameterMenu.ToggleState.On,false));
            railToggle=new ToolParameterMenu.ToggleData(flow,ToolParameterMenu.ToggleState.Off,false);
            filters.Add(railToggle);
            __0.legendFilters=filters.ToArray();
        }
        static void RailMaterial(GameObject __0){
            var anim=__0.GetComponent<KBatchedAnimController>();
            if(anim!=null && anim.materialType==KAnimBatchGroup.MaterialType.Default)
                anim.materialType=KAnimBatchGroup.MaterialType.Conduit;
        }
        static void MarkChanged(){ changed=true; }
        static bool SameColor(Color32 a,Color32 b){
            return a.r==b.r && a.g==b.g && a.b==b.b && a.a==b.a;
        }
        static bool OwnsFlow(ToolParameterMenu.ToggleData[] filters) {
            if(railToggle==null || !railToggle.IsOn || filters==null) return false;
            bool found=false;
            foreach(var filter in filters) {
                if(filter==null || filter.name!=ToolParameterMenu.FILTERLAYERS.CONDUITFLOW) continue;
                if(filter!=railToggle || found) return false;
                found=true;
            }
            return found;
        }
        static void UpdateRails(OverlayModes.SolidConveyor __instance){
            if(!OwnsFlow(__instance.legendFilters) || Game.Instance==null || ClusterManager.Instance==null) {
                if(activeRail!=null) EndRail();
                return;
            }
            var flow=Game.Instance.solidConduitFlow;
            int world=ClusterManager.Instance.activeWorldId;
            var manager=Game.Instance.solidConduitSystem;
            if(flow==null || manager==null) {
                if(activeRail!=null) EndRail();
                return;
            }
            if(activeRail!=flow || railWorld!=world){
                EndRail();
                activeRail=flow;
                railWorld=world;
                activeRail.onConduitsRebuilt+=MarkChanged;
                changed=true;
            }
            // Set the game's palette on entry and on palette changes only.
            // Reasserting globals every frame also fights other colour mods.
            var colors=GlobalAssets.Instance.colorSet;
            if(!paletteSet || !SameColor(arrow,colors.flowArrowColor) ||
                !SameColor(stripe,colors.flowStripeColor) || !SameColor(error,colors.flowErrorColor)) {
                Shader.SetGlobalColor("_ConduitFlowArrowColor",colors.flowArrowColor);
                Shader.SetGlobalColor("_ConduitFlowStripeColor",colors.flowStripeColor);
                Shader.SetGlobalColor("_ConduitFlowErrorColor",colors.flowErrorColor);
                arrow=colors.flowArrowColor;
                stripe=colors.flowStripeColor;
                error=colors.flowErrorColor;
                paletteSet=true;
            }
            if(!changed || manager.IsDirty) return;
            changed=false;
            // Same 12 shader bits as ConduitFlowKAnimVisualizer. Rail directions
            // use L/R/U/D, while the shader expects D/L/R/U in the low nibble.
            sinks.Clear();
            FlowUtilityNetwork last=null;
            var cells=flow.GetSOAInfo().Cells;
            int live=0;
            foreach(int cell in cells) {
                if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world || !flow.HasConduit(cell)) continue;
                live++;
                var go=Grid.Objects[cell,(int)ObjectLayer.SolidConduit];
                if(go==null) continue;
                RailBits bits;
                if(previous.TryGetValue(cell,out bits) && ReferenceEquals(bits.owner,go) && bits.anim!=null) {
                    if(bits.anim.materialType!=KAnimBatchGroup.MaterialType.Conduit ||
                        (bits.anim.customShaderParameters & FlowMask)!=bits.written) continue;
                } else {
                    // Rebuilding a rail in the same cell invalidates its old controller.
                    bits.owner=go;
                    bits.anim=go.GetComponent<KBatchedAnimController>();
                    if(bits.anim==null || bits.anim.materialType!=KAnimBatchGroup.MaterialType.Conduit) continue;
                    bits.original=bits.written=bits.anim.customShaderParameters & FlowMask;
                    if((bits.original&2048u)!=0) continue;
                }
                var network=flow.GetNetwork(flow.GetConduit(cell)) as FlowUtilityNetwork;
                bool hasSinks=network!=null && network.HasSinks;
                if(hasSinks && network!=last && visited.Add(network)) foreach(var end in network.sinks) sinks.Add(end.Cell);
                last=network;
                uint data=PackDirections(flow.GetPermittedFlow(cell),(int)manager.GetDisplayConnections(cell),hasSinks,hasSinks && sinks.Contains(cell));
                if(bits.written==data) continue;
                bits.written=data;
                previous[cell]=bits;
                SetBits(bits.anim,data);
            }
            visited.Clear();
            // Bound retained objects during long construction sessions. Normal
            // rebuilds only need the single traversal of the game's cell list.
            if(previous.Count>live+64) {
                foreach(var pair in previous) if(pair.Value.anim==null) retired.Add(pair.Key);
                foreach(int cell in retired) previous.Remove(cell);
                retired.Clear();
            }
        }
        internal static uint PackDirections(int directions,int connections,bool hasSinks,bool isSink){
            return (uint)(((directions&7)<<1)|((directions&8)>>3)|((connections&15)<<4)|
                (hasSinks?256:0)|(isSink?512:0)|2048);
        }
        static void SetBits(KBatchedAnimController anim,uint bits) {
            uint value=(anim.customShaderParameters & ~FlowMask) | bits;
            if(value==anim.customShaderParameters) return;
            anim.customShaderParameters=value;
            anim.SetDirty();
        }
        static void EndRail(){
            if(activeRail!=null) activeRail.onConduitsRebuilt-=MarkChanged;
            activeRail=null;
            railWorld=-1;
            paletteSet=false;
            visited.Clear();
            foreach(var pair in previous) {
                var bits=pair.Value;
                if(bits.anim!=null && bits.anim.materialType==KAnimBatchGroup.MaterialType.Conduit &&
                    (bits.anim.customShaderParameters & FlowMask)==bits.written)
                    SetBits(bits.anim,bits.original);
            }
            previous.Clear();
        }
    }
}
