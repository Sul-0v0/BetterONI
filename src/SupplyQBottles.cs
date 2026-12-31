using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using TMPro;

namespace OxygenOptional {
    internal static partial class SupplyQuality {
        static void BottleMenu(Dumpable __instance) {
            var item=__instance.GetComponent<Pickupable>();
            if(!Loose(item)) return;
            var pe=item.PrimaryElement;
            if(pe==null || pe.Element==null || !pe.Element.IsLiquid) return;
            ActionButton(__instance,"action_empty_contents","框选同种液瓶",
                "以这瓶"+pe.Element.tag.ProperNameStripLink()+"为样本。框选地面液瓶，确认后下达清空指令。",
                delegate { if(Loose(item)) SupplyBottleTool.Begin(pe.ElementID,item.GetMyWorldId()); });
        }
    }

    // Reuse the game's regular box dragger, including bounds, cursor and event-system restore.
    // No work gets created by a drag or by closing the confirmation window.
    public sealed class SupplyBottleTool : DragTool {
        static SupplyBottleTool tool;
        static readonly System.Reflection.FieldInfo Marked=AccessTools.Field(typeof(Dumpable),"isMarkedForDumping");
        static readonly System.Reflection.FieldInfo Area=AccessTools.Field(typeof(DragTool),"areaVisualizer");
        readonly List<Dumpable> targets=new List<Dumpable>();
        SimHashes liquid;
        int world;
        GameObject banner;

        internal static void Begin(SimHashes sample,int worldId) {
            if(PlayerController.Instance==null || CancelTool.Instance==null || Area==null || Marked==null ||
                (Area.GetValue(CancelTool.Instance) as GameObject)==null) return;
            if(tool==null) {
                var go=new GameObject("OO-Bottles");
                go.SetActive(false);
                go.transform.SetParent(PlayerController.Instance.transform,false);
                tool=go.AddComponent<SupplyBottleTool>();
            }
            tool.liquid=sample;
            tool.world=worldId;
            PlayerController.Instance.ActivateTool(tool);
        }
        protected override void OnPrefabInit() {
            foreach(string name in new[]{"boxCursor","areaVisualizer","areaVisualizerTextPrefab","areaColour"}) {
                var field=AccessTools.Field(typeof(DragTool),name);
                if(field!=null) field.SetValue(this,field.GetValue(CancelTool.Instance));
            }
            base.OnPrefabInit();
            interceptNumberKeysForPriority=false;
        }
        protected override void OnActivateTool() {
            base.OnActivateTool();
            SetMode(Mode.Box);
            targets.Clear();
            var rt=Controls.Rect(GameScreenManager.Instance.ssOverlayCanvas.transform,"OO-BottleHint",0,84,480,38);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,1f);
            Controls.Paint(rt,Controls.Slate);
            banner=rt.gameObject;
            var font=DetailsScreen.Instance.GetComponentInChildren<LocText>(true);
            var ui=new Controls(font!=null?font.font:TMP_Settings.defaultFontAsset);
            ui.Text(rt,"框选地面液瓶　·　"+liquid.CreateTag().ProperNameStripLink()+"　·　右键取消",
                0,0,480,38,16,Controls.Title,true,TextAlignmentOptions.Center);
        }
        protected override void OnDeactivateTool(InterfaceTool next) {
            if(banner!=null) UnityEngine.Object.Destroy(banner);
            targets.Clear();
            base.OnDeactivateTool(next);
        }
        static void Stop() {
            if(PlayerController.Instance.ActiveTool==tool) PlayerController.Instance.ActivateTool(SelectTool.Instance);
        }
        public override void OnRightClickDown(Vector3 pos,KButtonEvent e) {
            e.Consumed=true;
            Stop();
        }
        public override void OnKeyDown(KButtonEvent e) {
            if(e.TryConsume(global::Action.Escape)) { Stop(); return; }
            base.OnKeyDown(e);
        }
        internal static bool CanDump(Dumpable d,SimHashes sample,int worldId) {
            return ReadBottle(d,sample,worldId)!=null;
        }
        // Re-read the live component for each phase. Preview and confirmation
        // use the mass from that same check, never a cached drag-time value.
        static PrimaryElement ReadBottle(Dumpable d,SimHashes sample,int worldId) {
            if(d==null || Marked==null || (bool)Marked.GetValue(d) || d.GetMyWorldId()!=worldId) return null;
            var p=d.GetComponent<Pickupable>();
            if(!SupplyQuality.Loose(p)) return null;
            var pe=p.PrimaryElement;
            return pe!=null && pe.ElementID==sample && pe.Element!=null && pe.Element.IsLiquid && pe.Mass>0?pe:null;
        }
        protected override void OnDragTool(int cell,int distance) {
            if(Grid.WorldIdx[cell]!=world) return;
            var first=Grid.Objects[cell,(int)ObjectLayer.Pickupables];
            if(first==null) return;
            var p=first.GetComponent<Pickupable>();
            if(p==null) return;
            for(var node=p.objectLayerListItem;node!=null;node=node.nextItem) {
                if(node.gameObject==null) continue;
                var d=node.gameObject.GetComponent<Dumpable>();
                if(CanDump(d,liquid,world)) targets.Add(d);
            }
        }
        protected override void OnDragComplete(Vector3 from,Vector3 to) {
            var selected=targets.ToArray();
            var sample=liquid;
            int worldId=world;
            Stop();
            Entry.Attempt("EmptyBottles",delegate { Preview(selected,sample,worldId); });
        }
        internal static void Preview(Dumpable[] selected,SimHashes sample,int worldId) {
            var rows=new Dictionary<Dumpable,KeyValuePair<int,float>>();
            double total=0;
            foreach(var d in selected) {
                var pe=ReadBottle(d,sample,worldId);
                if(pe==null || rows.ContainsKey(d)) continue;
                float mass=pe.Mass;
                rows.Add(d,new KeyValuePair<int,float>(Grid.PosToCell(d.gameObject),mass));
                total+=mass;
            }
            SupplyDialog.Show("批量清空 · "+sample.CreateTag().ProperNameStripLink(),222,delegate(SupplyDialog dialog) {
                dialog.Line("可清空 "+rows.Count+" 瓶，共 "+total.ToString("0.######")+" 千克。",20,60,506,Controls.Title,18,true);
                dialog.Line("仅清空选区内仍在原处的地面液瓶，跳过已有指令和内容变化的瓶子。",20,106,506,Controls.Light,14);
                dialog.Btn("确认下令",390,136,Controls.Rose,delegate {
                    dialog.Deactivate();
                    if(ClusterManager.Instance.activeWorldId!=worldId) return;
                    foreach(var pair in rows) {
                        var d=pair.Key;
                        var pe=ReadBottle(d,sample,worldId);
                        if(pe!=null && Grid.PosToCell(d.gameObject)==pair.Value.Key &&
                           pe.Mass==pair.Value.Value) d.ToggleDumping();
                    }
                }).interactable=rows.Count>0;
            });
        }
    }
}
