using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class ColonyOverlays {
        internal static void Install(Harmony h, Settings s) {
            if(s.Get("WireLocator")==1) Entry.Attempt("WireLocator",delegate {
                circuits=AccessTools.Field(typeof(CircuitManager),"circuitInfo");
                bridges=AccessTools.Field(circuits.FieldType.GetGenericArguments()[0],"bridgeGroups");
                wires=AccessTools.Field(typeof(ElectricalUtilityNetwork),"wireGroups");
                if(bridges==null || wires==null) throw new MissingFieldException("Circuit wire groups");
                h.Patch(AccessTools.DeclaredMethod(typeof(UserMenu),"AppendToScreen"),
                    postfix:new HarmonyMethod(typeof(ColonyOverlays),"WireMenu"));
            });
            bool outlets=s.Get("FilterOutlets")==1, pressure=s.Get("HighGasOverlay")==1;
            if(!outlets && !pressure) return;
            Entry.Attempt("colony overlay view",delegate {
                showOutlets=outlets;
                h.Patch(AccessTools.DeclaredMethod(typeof(OverlayScreen),"OnSpawn"),
                    postfix:new HarmonyMethod(typeof(ColonyOverlays),"AttachView"));
                if(pressure) h.Patch(AccessTools.DeclaredMethod(typeof(OverlayLegend),"SetLegend",
                    new[]{typeof(OverlayModes.Mode),typeof(bool)}),
                    prefix:new HarmonyMethod(typeof(ColonyOverlays),"OxygenLegend"));
            });
        }

        static FieldInfo circuits,bridges,wires;
        struct Circuit {
            internal List<Wire>[] lines;
            internal List<WireUtilityNetworkLink>[] links;
            internal int count;
            internal float minimum;

            // The two arrays belong to the live circuit. Only check group sizes
            // while drawing the menu, even for very large shared grids.
            internal bool Read(GameObject owner) {
                if(owner==null || Game.Instance==null) return false;
                var line=owner.GetComponent<Wire>();
                var link=line==null?owner.GetComponent<WireUtilityNetworkLink>():null;
                if(line==null && (link==null || link.IsVirtual)) return false;
                var manager=Game.Instance.circuitManager;
                var system=Game.Instance.electricalConduitSystem;
                if(manager==null || system==null) return false;
                ushort id=line!=null?line.NetworkID:manager.GetCircuitID(link);
                if(id==CircuitManager.INVALID_ID) return false;
                var list=circuits.GetValue(manager) as IList;
                if(list==null || id>=list.Count) return false;
                var net=system.GetNetworkByID(id) as ElectricalUtilityNetwork;
                if(net==null || net.id!=id) return false;
                lines=wires.GetValue(net) as List<Wire>[];
                links=bridges.GetValue(list[id]) as List<WireUtilityNetworkLink>[];
                if(lines==null || links==null || lines.Length!=links.Length) return false;
                minimum=float.PositiveInfinity;
                float maximum=0;
                for(int i=0;i<lines.Length;i++) {
                    int n=(lines[i]==null?0:lines[i].Count)+(links[i]==null?0:links[i].Count);
                    if(n==0) continue;
                    float watts=Wire.GetMaxWattageAsFloat((Wire.WattageRating)i);
                    if(watts>maximum) maximum=watts;
                    if(watts<minimum) { minimum=watts; count=0; }
                    if(watts==minimum) count+=n;
                }
                return minimum<maximum && count>0;
            }

            // Advance relative to the selected object, so edits and circuit
            // rebuilds never invalidate a stored index or destination.
            internal Component Next(GameObject selected) {
                Component first=null,next=null;
                int low=int.MaxValue,following=int.MaxValue;
                int cursor=Grid.PosToCell(selected)*2+(selected.GetComponent<Wire>()==null?1:0);
                int world=ClusterManager.Instance.activeWorldId;
                bool atMinimum=false;
                for(int i=0;i<lines.Length;i++) {
                    if(Wire.GetMaxWattageAsFloat((Wire.WattageRating)i)!=minimum) continue;
                    for(int layer=0;layer<2;layer++) {
                        IList members=layer==0?(IList)lines[i]:links[i];
                        if(members==null) continue;
                        for(int j=0;j<members.Count;j++) {
                            var obj=members[j] as Component;
                            if(obj==null || (layer==1 && ((WireUtilityNetworkLink)obj).IsVirtual)) continue;
                            int cell=Grid.PosToCell(obj.gameObject);
                            if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world) continue;
                            int order=cell*2+layer;
                            if(order==cursor) atMinimum=true;
                            if(order<low) { low=order; first=obj; }
                            if(order>cursor && order<following) { following=order; next=obj; }
                        }
                    }
                }
                return atMinimum && next!=null?next:first;
            }
        }
        static void WireMenu(GameObject __0,UserMenuScreen __1) {
            var circuit=new Circuit();
            if(!circuit.Read(__0)) return;
            var label="定位电路薄弱处";
            string help="本电路最低额定功率为 "+circuit.minimum.ToString("0.##")+" 瓦，共 "+circuit.count+
                " 处。\n点击依次查看这些电线、电桥和接合板。";
            __1.AddButtons(new[]{new KIconButtonMenu.ButtonInfo("action_follow_cam",label,delegate {
                Entry.Attempt("WireLocator",delegate {
                    var live=new Circuit();
                    if(!live.Read(__0) || ClusterManager.Instance==null || SelectTool.Instance==null) return;
                    var next=live.Next(__0);
                    if(next==null) return;
                    var target=next.GetComponent<KSelectable>();
                    if(target!=null) SelectTool.Instance.SelectAndFocus(next.transform.position,target);
                });
            },tooltipText:help)});
        }

        static bool showOutlets;
        static void AttachView(OverlayScreen __instance) {
            var view=__instance.gameObject.AddComponent<ColonyOverlayView>();
            view.screen=__instance;
            if(showOutlets) view.outlets=new FilterOutletLabels();
        }
        const string GasKey="OO_HIGH_GAS";
        static void OxygenLegend(OverlayModes.Mode __0,List<OverlayLegend.OverlayInfo> ___overlayInfoList) {
            if(!(__0 is OverlayModes.Oxygen) || ___overlayInfoList==null || OverlayScreen.Instance==null) return;
            var view=OverlayScreen.Instance.GetComponent<ColonyOverlayView>();
            var info=___overlayInfoList.Find(i=>i.mode==OverlayModes.Oxygen.ID);
            if(view==null || info==null) return;
            // Generated legends keep the original breathing bands and diagrams.
            info.isProgrammaticallyPopulated=true;
            view.oxygen=__0;
            var filters=__0.legendFilters;
            if(filters!=null) foreach(var item in filters) if(item.name==GasKey) return;
            Strings.Add("STRINGS.UI.TOOLS.FILTERLAYERS."+GasKey+".NAME","高压气体");
            Strings.Add("STRINGS.UI.TOOLS.FILTERLAYERS."+GasKey+".TOOLTIP",
                "金色斜纹表示该格气体超过 4 千克。复制人是否受伤还取决于暴露时间和防护。");
            Array.Resize(ref filters,filters==null?1:filters.Length+1);
            filters[filters.Length-1]=new ToolParameterMenu.ToggleData(GasKey,ToolParameterMenu.ToggleState.Off,true);
            __0.legendFilters=filters;
        }
        internal static bool PressureOn(OverlayModes.Mode oxygen) {
            if(oxygen!=null && oxygen.legendFilters!=null)
                foreach(var item in oxygen.legendFilters) if(item.name==GasKey) return item.IsOn;
            return false;
        }
    }

    // UI objects belong to one game screen. No static colony references, no
    // added components on individual cells, wires or filters.
    internal sealed class ColonyOverlayView : MonoBehaviour {
        internal OverlayScreen screen;
        internal OverlayModes.Mode oxygen;
        internal FilterOutletLabels outlets;
        GasHatching pressure;
        void LateUpdate() {
            if(screen==null) return;
            var mode=screen.GetMode();
            if(outlets!=null) outlets.Update(mode);
            if(mode==OverlayModes.Oxygen.ID && ColonyOverlays.PressureOn(oxygen)) {
                if(pressure==null) pressure=new GasHatching();
                pressure.Update();
            } else if(pressure!=null) pressure.Hide();
        }
        void OnDisable() {
            if(outlets!=null) outlets.Hide();
            if(pressure!=null) pressure.Hide();
        }
        void OnDestroy() {
            if(outlets!=null) outlets.Dispose();
            if(pressure!=null) pressure.Dispose();
        }
        internal static bool Project(Camera camera,RectTransform canvas,Vector3 pos,out Vector2 point) {
            var screenPoint=camera.WorldToScreenPoint(pos);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screenPoint,null,out point);
        }
    }
}
