using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ViewQuality {
        static SolidConduitFlow activeRail;
        static int railWorld=-1;
        static bool changed;
        static readonly Dictionary<KBatchedAnimController,uint> previous=new Dictionary<KBatchedAnimController,uint>();

        static void RegisterViews(Harmony h,Settings s){
            if(s.Get("RailDirection")!=1) return;
            Entry.Attempt("rail direction",delegate{
                var mode=typeof(OverlayModes.SolidConveyor);
                h.Patch(AccessTools.DeclaredMethod(typeof(OverlayLegend),"SetLegend",new[]{typeof(OverlayModes.Mode),typeof(bool)}),
                    prefix:Hook("RailLegend"));
                h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitConfig),"DoPostConfigureComplete"),postfix:Hook("RailMaterial"));
                h.Patch(AccessTools.DeclaredMethod(mode,"Update"),postfix:Hook("UpdateRails"));
                h.Patch(AccessTools.DeclaredMethod(mode,"Disable"),prefix:Hook("EndRail"));
            });
        }
        static void RailLegend(OverlayModes.Mode __0,List<OverlayLegend.OverlayInfo> ___overlayInfoList){
            if(!(__0 is OverlayModes.SolidConveyor) || ___overlayInfoList==null) return;
            // Only the generated legend populates a ToolParameterMenu. Retain
            // the stock conveyor input/output entries and diagrams.
            var info=___overlayInfoList.Find(i=>i.mode==OverlayModes.SolidConveyor.ID);
            if(info==null){
                info=new OverlayLegend.OverlayInfo{mode=OverlayModes.SolidConveyor.ID,
                    name=STRINGS.UI.OVERLAYS.CONVEYOR.NAME,diagrams=new List<GameObject>()};
                ___overlayInfoList.Add(info);
            }
            info.isProgrammaticallyPopulated=true;
            string flow=ToolParameterMenu.FILTERLAYERS.CONDUITFLOW;
            var filters=__0.legendFilters==null?new List<ToolParameterMenu.ToggleData>():new List<ToolParameterMenu.ToggleData>(__0.legendFilters);
            if(filters.Exists(f=>f.name==flow)) return;
            if(filters.Count==0) filters.Add(new ToolParameterMenu.ToggleData(
                ToolParameterMenu.FILTERLAYERS.CONDUITS,ToolParameterMenu.ToggleState.On,false));
            filters.Add(new ToolParameterMenu.ToggleData(flow,ToolParameterMenu.ToggleState.Off,false));
            __0.legendFilters=filters.ToArray();
        }
        static void RailMaterial(GameObject __0){
            var anim=__0.GetComponent<KBatchedAnimController>();
            if(anim!=null && anim.materialType==KAnimBatchGroup.MaterialType.Default)
                anim.materialType=KAnimBatchGroup.MaterialType.Conduit;
        }
        static void MarkChanged(){ changed=true; }
        static void UpdateRails(OverlayModes.SolidConveyor __instance){
            var filters=__instance.legendFilters;
            bool on=false;
            if(filters!=null) foreach(var filter in filters)
                if(filter.name==ToolParameterMenu.FILTERLAYERS.CONDUITFLOW && filter.IsOn) { on=true; break; }
            if(!on || Game.Instance==null || ClusterManager.Instance==null) {
                if(activeRail!=null) EndRail();
                return;
            }
            var flow=Game.Instance.solidConduitFlow;
            int world=ClusterManager.Instance.activeWorldId;
            if(flow==null || Game.Instance.solidConduitSystem==null) return;
            // Match ConduitMode.Update even when rails are the first flow overlay opened.
            var colors=GlobalAssets.Instance.colorSet;
            Shader.SetGlobalColor("_ConduitFlowArrowColor",colors.flowArrowColor);
            Shader.SetGlobalColor("_ConduitFlowStripeColor",colors.flowStripeColor);
            Shader.SetGlobalColor("_ConduitFlowErrorColor",colors.flowErrorColor);
            if(activeRail!=flow || railWorld!=world){
                EndRail();
                activeRail=flow;
                railWorld=world;
                activeRail.onConduitsRebuilt+=MarkChanged;
                changed=true;
            }
            if(!changed || Game.Instance.solidConduitSystem.IsDirty) return;
            changed=false;
            // Same 12 shader bits as ConduitFlowKAnimVisualizer. Rail directions
            // use L/R/U/D, while the shader expects D/L/R/U in the low nibble.
            var manager=Game.Instance.solidConduitSystem;
            var visited=new HashSet<FlowUtilityNetwork>();
            var sinks=new HashSet<int>();
            foreach(int cell in flow.GetSOAInfo().Cells) {
                if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world || !flow.HasConduit(cell)) continue;
                var go=Grid.Objects[cell,(int)ObjectLayer.SolidConduit];
                if(go==null) continue;
                var anim=go.GetComponent<KBatchedAnimController>();
                if(anim==null || anim.materialType!=KAnimBatchGroup.MaterialType.Conduit) continue;
                var network=flow.GetNetwork(flow.GetConduit(cell)) as FlowUtilityNetwork;
                bool hasSinks=network!=null && network.HasSinks;
                if(hasSinks && visited.Add(network)) foreach(var end in network.sinks) sinks.Add(end.Cell);
                uint data=PackDirections(flow.GetPermittedFlow(cell),(int)manager.GetDisplayConnections(cell),hasSinks,hasSinks && sinks.Contains(cell));
                if(!previous.ContainsKey(anim)) previous.Add(anim,anim.customShaderParameters & 4095u);
                SetBits(anim,data);
            }
        }
        internal static uint PackDirections(int directions,int connections,bool hasSinks,bool isSink){
            return (uint)(((directions&7)<<1)|((directions&8)>>3)|((connections&15)<<4)|
                (hasSinks?256:0)|(isSink?512:0)|2048);
        }
        static void SetBits(KBatchedAnimController anim,uint bits) {
            uint value=(anim.customShaderParameters & ~4095u) | bits;
            if(value==anim.customShaderParameters) return;
            anim.customShaderParameters=value;
            anim.SetDirty();
        }
        static void EndRail(){
            if(activeRail!=null) activeRail.onConduitsRebuilt-=MarkChanged;
            activeRail=null;
            railWorld=-1;
            foreach(var pair in previous) if(pair.Key!=null) SetBits(pair.Key,pair.Value);
            previous.Clear();
        }
    }
}
