using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class SpaceQuality {
        internal static void Install(Harmony h,Settings s) {
            if(s.Get("LocateHijack")==1) Entry.Attempt("LocateHijack",delegate {
                Post(h,typeof(HijackedHeadquartersConfig),"DoPostConfigureComplete","AddPrinter");
                Post(h,typeof(ImmigrantScreen),"OnShow","ImmigrantsShown");
            });
            if(!DlcManager.IsExpansion1Active()) {
                if(s.Get("BlockedLaunch")==1) Entry.Attempt("BlockedLaunch",delegate {
                    Post(h,typeof(ConditionFlightPathIsClear),"GetStatusItem","LinkCondition");
                    Post(h,typeof(ConditionFlightPathIsClear),"HasModuleAccessToSpace","TakeObstruction");
                });
                return;
            }
            if(s.Get("EngineIcons")==1) Entry.Attempt("EngineIcons",delegate {
                Post(h,typeof(ClusterMapVisualizer),"Show","RocketShown");
            });
            if(s.Get("ReturnBed")==1) Entry.Attempt("ReturnBed",delegate {
                Post(h,typeof(MinionAssignablesProxyConfig),"CreatePrefab","AddMemory");
                Post(h,typeof(AssignableSideScreen),"ChangeAssignment","ManualBed");
                var migrate=AccessTools.DeclaredMethod(typeof(ClusterManager),"MigrateMinion",
                    new[]{typeof(MinionIdentity),typeof(int),typeof(int)});
                if(migrate==null) throw new MissingMethodException("ClusterManager.MigrateMinion");
                h.Patch(migrate,prefix:new HarmonyMethod(typeof(SpaceQuality),"Leaving"),
                    postfix:new HarmonyMethod(typeof(SpaceQuality),"Arriving"));
            });
            if(s.Get("UnloadArtifacts")==1) Entry.Attempt("UnloadArtifacts",delegate {
                Post(h,typeof(RocketModuleCluster),"OnSpawn","AddUnload");
            });
        }
        static void Post(Harmony h,Type type,string name,string method) {
            var source=AccessTools.DeclaredMethod(type,name);
            if(source==null) throw new MissingMethodException(type.FullName,name);
            h.Patch(source,postfix:new HarmonyMethod(typeof(SpaceQuality),method));
        }

        static void AddPrinter(GameObject __0) { __0.AddOrGet<SpacePrintReturn>(); }
        internal static GameObject Destination() {
            var go=HijackedHeadquarters.Instance.PrinterceptorInstance;
            if(go==null || !go.activeInHierarchy || go.GetComponent<KSelectable>()==null) return null;
            var state=go.GetSMI<HijackedHeadquarters.Instance>();
            return state!=null && state.sm.passcodeUnlocked.Get(state)?go:null;
        }
        static void ImmigrantsShown(ImmigrantScreen __instance,bool __0,KButton ___rejectButton) {
            if(!__0 || ___rejectButton==null) return;
            Entry.Attempt("LocateHijack",delegate {
                var anchor=___rejectButton.transform as RectTransform;
                Transform parent=anchor.parent;
                var old=parent.Find("OO-LocatePrinter")??anchor.Find("OO-LocatePrinter");
                bool visible=Destination()!=null;
                if(old!=null) { old.gameObject.SetActive(visible); return; }
                if(!visible) return;
                var font=___rejectButton.GetComponentInChildren<LocText>(true);
                var ui=new Controls(font!=null?font.font:TMP_Settings.defaultFontAsset);
                var b=ui.Button(parent,"OO-LocatePrinter","定位截能仪",0,0,146,42,Controls.Neutral,
                    delegate { Visit(__instance); });
                var rt=(RectTransform)b.transform;
                if(parent.GetComponent<HorizontalLayoutGroup>()!=null) {
                    rt.SetSiblingIndex(anchor.GetSiblingIndex());
                    var size=b.gameObject.AddComponent<LayoutElement>();
                    size.preferredWidth=size.minWidth=146;
                    size.preferredHeight=size.minHeight=42;
                } else {
                    rt.SetParent(anchor,false);
                    rt.anchorMin=rt.anchorMax=new Vector2(0,.5f);
                    rt.pivot=new Vector2(1,.5f);
                    rt.anchoredPosition=new Vector2(-12,0);
                    rt.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                }
            });
        }
        internal static void Visit(ImmigrantScreen screen) {
            var go=Destination();
            if(go==null || screen==null || screen.Telepad==null || !Immigration.Instance.ImmigrantsAvailable) return;
            var back=go.GetComponent<SpacePrintReturn>();
            if(back==null) return;
            back.source=screen.Telepad;
            screen.OnPressBack();
            SelectTool.Instance.SelectAndFocus(go.transform.position,go.GetComponent<KSelectable>());
        }

        [ThreadStatic] static bool checking;
        [ThreadStatic] static int obstruction;
        static StatusItem linked;
        static void LinkCondition(StatusItem __result) {
            if(__result==null || __result==linked || __result!=Db.Get().BuildingStatusItems.PathNotClear) return;
            linked=__result;
            linked.statusItemClickCallback+=ShowBlock;
        }
        static void TakeObstruction(bool __result,ref int __1) {
            if(checking && !__result) obstruction=__1;
        }
        internal static int Recheck(ConditionFlightPathIsClear condition) {
            obstruction=-1;
            checking=true;
            try {
                // U60 leaves obstructedTile at -1. Capture the actual out parameter only
                // during this click's native recheck, without another pass over the column.
                condition.Update();
                return Grid.IsValidCell(obstruction) && Grid.IsSolidCell(obstruction)?obstruction:-1;
            } finally { checking=false; }
        }
        static GameObject marker;
        internal static void ShowBlock(object data) {
            var condition=data as ConditionFlightPathIsClear;
            if(condition==null) return;
            if(marker!=null) UnityEngine.Object.Destroy(marker);
            Entry.Attempt("BlockedLaunch",delegate {
                int cell=Recheck(condition);
                if(cell<0) return;
                CameraController.Instance.SnapTo(Grid.CellToPosCCC(cell,Grid.SceneLayer.Ore),8f);
                Game.Instance.StartCoroutine(ShowMarker(cell));
            });
        }
        static IEnumerator ShowMarker(int cell) {
            var canvas=GameScreenManager.Instance.ssOverlayCanvas.transform as RectTransform;
            var rt=Controls.Rect(canvas,"OO-Blocker",0,0,52,52);
            marker=rt.gameObject;
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.one*.5f;
            var red=Controls.RGB(255,128,92);
            Controls.Line(rt,26,2,52,4,0,red);
            Controls.Line(rt,26,50,52,4,0,red);
            Controls.Line(rt,2,26,52,4,90,red);
            Controls.Line(rt,50,26,52,4,90,red);
            float until=Time.unscaledTime+4f;
            while(rt!=null && Time.unscaledTime<until && Grid.IsValidCell(cell) && Grid.IsSolidCell(cell)) {
                Vector2 point;
                var screen=Camera.main.WorldToScreenPoint(Grid.CellToPosCCC(cell,Grid.SceneLayer.Ore));
                if(RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen,null,out point))
                    rt.localPosition=new Vector3(point.x,point.y,0);
                yield return null;
            }
            if(rt!=null) UnityEngine.Object.Destroy(rt.gameObject);
        }
    }

    public sealed class SpacePrintReturn : KMonoBehaviour {
        internal Telepad source;
        protected override void OnSpawn() {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
        }
        void OnMenu(object data) {
            if(source==null || !Immigration.Instance.ImmigrantsAvailable || ImmigrantScreen.instance==null ||
               ImmigrantScreen.instance.Telepad!=source) return;
            SupplyQuality.ActionButton(this,"action_move_to_storage","返回打印舱","回到刚才的候选页，保留本次打印机会。",Back);
        }
        internal void Back() {
            var screen=ImmigrantScreen.instance;
            if(source==null || screen==null || screen.Telepad!=source || !Immigration.Instance.ImmigrantsAvailable) return;
            SelectTool.Instance.SelectAndFocus(source.transform.position,source.GetComponent<KSelectable>());
            source=null;
            screen.Show(true);
        }
    }
}

