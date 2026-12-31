using System;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // One component per native box visualizer, active only while that box is shown.
    // Never substitute a drag tool, its text, its filter or its completion path.
    internal sealed class DragAssist : MonoBehaviour {
        internal static readonly Color AreaGreen=new Color32(114,227,153,255);
        static bool keep,lockText,roomArea;
        static Color lockedColor;
        internal static bool Deferred { get; private set; }
        static int tint;
        static float font;
        static DragAssist current;
        DragTool tool;
        SpriteRenderer frame;
        LocText label;
        Vector3 originalScale;
        float originalEm;
        Material tinted;
        Color original,applied;
        int world;
        DragRoomCount cells;
        int lastCount;
        bool lastPartial;
        string roomText;
        readonly Vector3[] corners=new Vector3[4];
        Rect safe;
        int screenWidth,screenHeight;

        internal static DragTool Active {
            get {
                var a=current;
                if(ReferenceEquals(a,null) || a==null || a.tool==null || !a.tool.Dragging ||
                   App.isLoading || App.IsExiting || PlayerController.Instance==null ||
                   PlayerController.Instance.ActiveTool!=a.tool || ClusterManager.Instance==null ||
                   ClusterManager.Instance.activeWorldId!=a.world) return null;
                return a.tool;
            }
        }
        internal static void Install(Harmony h,Settings s) {
            keep=s.Get("DragKeepVisible")==1;
            roomArea=s.Get("DragRoomArea")==1;
            // Preserve the original white-text preference as a white lock.
            lockText=s.Get("DragTextContrast")==1;
            if(lockText) lockedColor=Rgb(s.GetOrStock(Option.ByKey("DragTextRGB")));
            tint=s.Get("DragTintRGB");
            font=s.GetOrStock(Option.ByKey("DragFontPercent"))*.01f;
            bool pan=s.Get("DragEdgePan")==1;
            foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) {
                if(!String.Equals(a.GetName().Name,"KSmartDragTool",StringComparison.OrdinalIgnoreCase)) continue;
                Deferred=true;
                Debug.Log("[OxygenOptional] Smart Drag Tool active. Deferring box and camera controls.");
                return;
            }
            if(!keep && !roomArea && !lockText && tint==0 && font==1f && !pan) return;
            // Stock release, cancellation and tool switches all retire the old
            // label here, before a blueprint cancellation can destroy any targets.
            h.Patch(AccessTools.DeclaredMethod(typeof(DragTool),"RemoveCurrentAreaText"),
                prefix:new HarmonyMethod(typeof(DragAssist),"Retire"));
            h.Patch(AccessTools.DeclaredMethod(typeof(DragTool),"OnLeftClickDown"),
                postfix:new HarmonyMethod(typeof(DragAssist),"Begin"){priority=Priority.Last});
            if(roomArea) h.Patch(AccessTools.DeclaredMethod(typeof(HoverTextConfiguration),"DrawInstructions"),
                postfix:new HarmonyMethod(typeof(DragAssist),"AfterInstructions"));
            if(pan) DragEdgePan.Install(h,s.GetOrStock(Option.ByKey("DragEdgeRange")),
                s.GetOrStock(Option.ByKey("DragEdgeSpeed")));
        }
        static void Begin(DragTool __instance,Guid ___areaVisualizerText,SpriteRenderer ___areaVisualizerSpriteRenderer) {
            var box=___areaVisualizerSpriteRenderer;
            if(!__instance.Dragging || box==null || !box.gameObject.activeInHierarchy ||
               ClusterManager.Instance==null || PlayerController.Instance==null ||
               PlayerController.Instance.ActiveTool!=__instance) return;
            // Leave third-party cursors, labels and custom gestures alone.
            if(__instance.GetType().Assembly!=typeof(DragTool).Assembly && !(__instance is SupplyBottleTool)) return;
            try {
                if(current!=null) current.End();
                var helper=box.GetComponent<DragAssist>();
                if(helper==null) helper=box.gameObject.AddComponent<DragAssist>();
                current=helper;
                helper.tool=__instance;
                helper.frame=box;
                helper.world=ClusterManager.Instance.activeWorldId;
                helper.enabled=true;
                helper.StartBox(___areaVisualizerText);
            } catch(Exception e) { Fail(e); }
        }
        static void Retire(DragTool __instance) {
            if(current!=null && current.tool==__instance) current.End();
        }
        static void Fail(Exception e) {
            if(current!=null) current.End();
            Debug.LogWarning("[OxygenOptional] Drag assistance skipped for this selection: "+e);
        }
        static Color Rgb(int value) {
            int rgb=value-1;
            return new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        }
        void StartBox(Guid id) {
            if(tint!=0) {
                // DragTool already instantiated a separate material in OnPrefabInit.
                tinted=frame.material;
                if(tinted!=null) {
                    original=tinted.color;
                    applied=Rgb(tint);
                    applied.a=original.a;
                    tinted.color=applied;
                    applied=tinted.color;
                }
            }
            if(id==Guid.Empty || NameDisplayScreen.Instance==null || (!keep && !lockText && tinted==null && font==1f)) return;
            // Resolve once. The stock lookup walks a list and can also return null.
            var go=NameDisplayScreen.Instance.GetWorldText(id);
            if(go==null) return;
            label=go.GetComponent<LocText>();
            if(label==null) return;
            originalScale=label.transform.localScale;
            originalEm=Mathf.Abs(label.transform.lossyScale.y)*label.fontSize;
            if(font!=1f) label.transform.localScale=Scale(font);
            // The stock tool has already copied its original tint to the label.
            // Only override that tint if the user picked a frame or text colour.
            if(lockText || tinted!=null) {
                var ink=lockText?lockedColor:applied;
                ink.a=label.color.a;
                label.color=ink;
            }
            if(keep) MeasureHud();
        }

        // Draw inside the tool's existing shadow bar. The game owns the text
        // pool, typeface, line height, positioning and lifetime of the hint.
        static void AfterInstructions(HoverTextConfiguration __instance,HoverTextDrawer drawer) {
            var active=Active;
            if(ReferenceEquals(active,null) || drawer==null || __instance==null ||
               __instance.gameObject!=active.gameObject ||
               __instance.GetType().Assembly!=typeof(HoverTextConfiguration).Assembly) return;
            try {
                // Cancel and Deconstruct pass a null style for their own
                // instructions. The drawer then uses the native widget defaults.
                var style=__instance.Styles_BodyText.Standard;
                if(style==null) style=__instance.Styles_Instruction.Standard;
                string text=current.RoomText();
                if(text==null) return;
                drawer.NewLine(26);
                drawer.DrawText(text,style,AreaGreen,true);
            } catch(Exception e) { Fail(e); }
        }
        string RoomText() {
            if(frame==null) return null;
            var centre=frame.transform.position;
            var size=frame.size;
            if(size.x<.5f || size.y<.5f) return null;
            var clock=SpeedControlScreen.Instance;
            cells.Update(Mathf.RoundToInt(centre.x-size.x*.5f),Mathf.RoundToInt(centre.y-size.y*.5f),
                Mathf.RoundToInt(size.x),Mathf.RoundToInt(size.y),world,Time.unscaledTime,
                clock!=null && clock.IsPaused);
            bool partial=cells.Unknown>0;
            if(roomText==null || lastCount!=cells.Available || lastPartial!=partial) {
                lastCount=cells.Available;
                lastPartial=partial;
                roomText=(partial?"「已探明可用房间面积 ":"「可用房间面积 ")+lastCount.ToString()+" 格」";
            }
            return roomText;
        }
        Vector3 Scale(float n) { return new Vector3(originalScale.x*n,originalScale.y*n,originalScale.z); }
        void End() {
            if(current==this) current=null;
            tool=null;
            label=null;
            frame=null;
            if(enabled) enabled=false;
            var material=tinted;
            tinted=null;
            // This is a prefix on a stock cleanup path. A broken custom shader
            // must never prevent a click from finishing (or cancelling) an order.
            try {
                if(material!=null && material.color==applied) material.color=original;
            } catch(Exception e) { Debug.LogWarning("[OxygenOptional] Restoring drag tint: "+e); }
            cells.Reset();
        }
        void OnDisable() { if(current==this) End(); }
        void OnDestroy() {
            if(ReferenceEquals(current,this)) current=null;
        }
        void LateUpdate() {
            if(current!=this) return;
            try {
                if(Active==null || frame==null) { End(); return; }
                if(keep && label!=null && label.isActiveAndEnabled) Place();
            } catch(Exception e) { Fail(e); }
        }

        // No UI tree searches per frame. During a drag the event system is locked.
        void MeasureHud() {
            screenWidth=Screen.width;
            screenHeight=Screen.height;
            float ui=1f;
            var manager=GameScreenManager.Instance;
            if(manager!=null && manager.ssOverlayCanvas!=null) {
                var rt=manager.ssOverlayCanvas.transform as RectTransform;
                if(rt!=null && rt.rect.height>1) ui=screenHeight/rt.rect.height;
            }
            safe=Rect.MinMaxRect(10,Mathf.Min(screenHeight*.2f,110*ui),screenWidth-10,
                screenHeight-Mathf.Min(screenHeight*.18f,100*ui));
            var detail=DetailsScreen.Instance;
            if(detail!=null && detail.target!=null) Reserve(detail.transform as RectTransform);
            var plan=PlanScreen.Instance;
            if(plan!=null) Reserve(plan.BuildButtonBGPanel);
            var tools=ToolMenu.Instance;
            if(tools!=null && tools.toolParameterMenu!=null) {
                var content=tools.toolParameterMenu.content;
                if(content!=null) Reserve(content.transform as RectTransform);
            }
        }
        void Reserve(RectTransform panel) {
            if(panel==null || !panel.gameObject.activeInHierarchy) return;
            Canvas c=panel.GetComponentInParent<Canvas>();
            if(c==null) return;
            c=c.rootCanvas;
            var camera=c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera;
            panel.GetWorldCorners(corners);
            Vector2 lo=RectTransformUtility.WorldToScreenPoint(camera,corners[0]);
            Vector2 hi=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
            if(hi.y<=safe.yMin || lo.y>=safe.yMax || lo.x>=safe.xMax || hi.x<=safe.xMin) return;
            if(lo.x>screenWidth*.55f) safe.xMax=Mathf.Min(safe.xMax,lo.x-8);
            if(hi.x<screenWidth*.45f) safe.xMin=Mathf.Max(safe.xMin,hi.x+8);
        }
        void Place() {
            var camera=Game.MainCamera;
            if(camera==null || !camera.orthographic || camera.orthographicSize<=0 || originalEm<=0) return;
            if(Screen.width!=screenWidth || Screen.height!=screenHeight) MeasureHud();
            if(safe.width<32 || safe.height<32) return;
            float px=screenHeight/(2f*camera.orthographicSize);
            var size=frame.size;
            if(size.x<.5f || size.y<.5f) return;
            var t=label.transform;
            // Preserve native scale at normal zoom. Very distant selections
            // still get a readable floor, and very close ones must fit the HUD.
            var bounds=label.textBounds;
            Vector2 half=new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x)),
                Mathf.Max(Mathf.Abs(bounds.min.y),Mathf.Abs(bounds.max.y)));
            if(half.x<1 || half.y<1) half=new Vector2(label.fontSize*4,label.fontSize);
            float scale=font*Mathf.Max(1f,14f/(px*originalEm));
            half=Vector2.Scale(half,new Vector2(Mathf.Abs(originalScale.x),Mathf.Abs(originalScale.y)))*px;
            var box=frame.transform.position;
            scale=Mathf.Min(scale,Mathf.Min((safe.width-12)/(2*half.x),(safe.height-12)/(2*half.y)));
            var wanted=Scale(scale);
            if(t.localScale!=wanted) t.localScale=wanted;
            half=half*scale+new Vector2(5f,5f);
            var center=camera.WorldToScreenPoint(box);
            var was=t.position;
            Vector2 xy=DragPlacement.Fit(safe,center,size*(px*.5f),half,KInputManager.GetMousePos());
            var p=camera.ScreenToWorldPoint(new Vector3(xy.x,xy.y,center.z));
            p.z=was.z;
            if((was-p).sqrMagnitude>.0000001f) t.position=p;
        }
    }
}
