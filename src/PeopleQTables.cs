using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class PeopleQuality {
        // Rebuilt world dividers and rows may emit a zero scroll callback in LateUpdate.
        // Capture the visible food, not the index of a column (groups and medicines
        // share the scroller), including nearest neighbours if the food disappears.
        // TableRow's content and world-divider ScrollRects each feed a shared
        // position. A newly laid out child can report 0 after RefreshRows
        // even when every existing row is still scrolled to the right.
        static bool AcceptFoodScroll(TableScreen ___screen,Vector2 __0) {
            if(!(___screen is ConsumablesTableScreen) || __0.x>.0001f ||
                Input.GetMouseButton(0) || Input.GetMouseButtonUp(0) ||
                Input.mouseScrollDelta.sqrMagnitude>0 || Input.GetKey(KeyCode.LeftArrow) ||
                Input.GetKey(KeyCode.Home)) return true;
            TableRow head;
            var bar=DietHeader(___screen,out head);
            if(bar==null || bar.content==null || bar.content.rect.width<=View(bar).rect.width ||
                bar.horizontalNormalizedPosition<.001f) return true;
            FoodRestore restore;
            if(foodRestores.TryGetValue(___screen,out restore)) restore.Sync=true;
            return false;
        }
        struct FoodPosition {
            internal Dictionary<string,TableColumn> Columns;
            internal string First,Previous,Next;
            internal float Offset;
        }
        sealed class FoodRestore {
            internal FoodPosition Position;
            internal int Remaining;
            internal bool Sync;
        }
        static readonly ConditionalWeakTable<TableScreen,FoodRestore> foodRestores=
            new ConditionalWeakTable<TableScreen,FoodRestore>();
        static void FoodVisibility(TableScreen __instance,bool __0) {
            // TableScreen stops all coroutines on hide. A reopened screen must
            // never enqueue work on the abandoned iterator.
            if(!__0 && __instance is ConsumablesTableScreen) foodRestores.Remove(__instance);
        }
        static ScrollRect DietHeader(TableScreen screen,out TableRow header) {
            header=screen.rows.Find(row=>row!=null && row.rowType==TableRow.RowType.Header);
            if(header==null) return null;
            var pane=header.GetScroller("consumableScroller");
            return pane==null?null:pane.transform.parent.GetComponent<ScrollRect>();
        }
        static RectTransform View(ScrollRect bar) { return bar.viewport!=null?bar.viewport:(RectTransform)bar.transform; }
        static float FoodX(RectTransform view,GameObject widget) {
            var r=(RectTransform)widget.transform;
            return view.InverseTransformPoint(r.TransformPoint(r.rect.center)).x-view.rect.xMin;
        }
        static void BeforeFoodRefresh(TableScreen __instance,Dictionary<string,TableColumn> ___columns,out FoodPosition __state) {
            __state=new FoodPosition();
            if(!(__instance is ConsumablesTableScreen) || !__instance.isActiveAndEnabled) return;
            TableRow head;
            var bar=DietHeader(__instance,out head);
            if(bar==null || bar.content==null || bar.horizontalNormalizedPosition<.001f) return;
            var view=View(bar);
            if(bar.content.rect.width<=view.rect.width) return;
            float first=view.rect.width,next=float.MaxValue,prior=float.MinValue;
            var pos=new FoodPosition{Columns=___columns};
            foreach(var p in ___columns) {
                GameObject go;
                if(!(p.Value is ConsumableInfoTableColumn) || !p.Value.widgets_by_row.TryGetValue(head,out go) || go==null || !go.activeInHierarchy) continue;
                float x=FoodX(view,go);
                if(x<0) { if(x>prior) {prior=x; pos.Previous=p.Key;} }
                else if(x<first) {
                    if(pos.First!=null){ next=first; pos.Next=pos.First; }
                    first=x; pos.First=p.Key;
                } else if(x<next) { next=x; pos.Next=p.Key; }
            }
            if(pos.First!=null) { pos.Offset=first; __state=pos; }
        }
        static void AfterFoodRefresh(TableScreen __instance,FoodPosition __state) {
            if(__state.First==null || !__instance.isActiveAndEnabled) return;
            FoodRestore restore;
            bool start=!foodRestores.TryGetValue(__instance,out restore);
            if(start) {
                restore=new FoodRestore();
                foodRestores.Add(__instance,restore);
            }
            restore.Position=__state;
            restore.Remaining=4;
            restore.Sync=true;
            if(start) __instance.StartCoroutine(RestoreFood(__instance,restore));
        }
        static IEnumerator RestoreFood(TableScreen screen,FoodRestore restore) {
            // The initial layout rebuild and the next frame's freshly enabled
            // divider can each issue their own scroll event. Re-evaluate through
            // the short rebuild only, never while the player drags the thumb.
            float lastRange=0;
            try {
                while(restore.Remaining>0) {
                    yield return null;
                    if(screen==null || !screen.isActiveAndEnabled || !screen.IsScreenActive() ||
                        Input.GetMouseButton(0) || Input.mouseScrollDelta.sqrMagnitude>0) yield break;
                    TableRow head;
                    var bar=DietHeader(screen,out head);
                    if(bar==null || bar.content==null) yield break;
                    var view=View(bar);
                    float range=bar.content.rect.width-view.rect.width;
                    if(range<=0) yield break;
                    var pos=restore.Position;
                    restore.Remaining--;
                    for(int i=0;i<3;i++) {
                        string key=i==0?pos.First:i==1?pos.Next:pos.Previous;
                        TableColumn column; GameObject widget;
                        if(key==null || !pos.Columns.TryGetValue(key,out column) ||
                            !column.widgets_by_row.TryGetValue(head,out widget) || widget==null || !widget.activeInHierarchy) continue;
                        // Sync new rows on the first and final layouts. In between,
                        // only resync for a rejected divider event or actual motion.
                        bool sync=restore.Sync || restore.Remaining==0 || lastRange!=range;
                        restore.Sync=false;
                        lastRange=range;
                        float dx=FoodX(view,widget)-pos.Offset;
                        if(Math.Abs(dx)>.5f) {
                            float before=bar.horizontalNormalizedPosition;
                            screen.SetScrollersDirty(Mathf.Clamp01(before+dx/range));
                            // A changed target positions all rows immediately.
                            // Keep the fallback for the native 0.001 dead zone.
                            if(bar.horizontalNormalizedPosition!=before) break;
                            sync=true;
                        }
                        if(sync) screen.PositionScrollers();
                        break;
                    }
                }
            } finally {
                FoodRestore active;
                if(foodRestores.TryGetValue(screen,out active) && active==restore) foodRestores.Remove(screen);
            }
        }
        static void SizeTable(TableScreen __instance,bool __0) {
            if(!__0 || !(__instance is ConsumablesTableScreen || __instance is VitalsTableScreen)) return;
            var fit=__instance.GetComponent<PeopleHeight>() ?? __instance.gameObject.AddComponent<PeopleHeight>();
            fit.RefreshSize();
        }
    }

    // Keep the native top-right pivot and header. Only the list changes height.
    internal sealed class PeopleHeight : MonoBehaviour {
        bool changing,initialized;
        float baseline;
        LayoutElement size,listSize;
        float listBaseline;
        RectTransform listPanel,adaptiveContent,foodBorder;
        ConsumablesTableScreen diet;
        float lastContentHeight,foodBorderHeight;
        float FitList(float height) {
            // The stock window has a fixed-height list and a flexible header.
            // Allocate extra space to the list first or the header eats the
            // entire increase, leaving room for just the original three rows.
            if(listPanel==null) {
                var table=GetComponent<TableScreen>();
                if(table==null || table.header_content_transform==null || table.scroll_content_transform==null) return height;
                Transform panel=table.scroll_content_transform;
                while(panel.parent!=null && panel.parent!=transform &&
                    !table.header_content_transform.IsChildOf(panel.parent)) panel=panel.parent;
                if(panel.parent==null || table.header_content_transform.IsChildOf(panel)) return height;
                listPanel=panel as RectTransform;
                if(listPanel==null) return height;
                listSize=listPanel.GetComponent<LayoutElement>() ?? listPanel.gameObject.AddComponent<LayoutElement>();
                listBaseline=Mathf.Max(listSize.minHeight,listSize.preferredHeight);
                if(listBaseline<1 || listBaseline>=baseline) listBaseline=baseline-110;
                adaptiveContent=table.scroll_content_transform as RectTransform;
                diet=table as ConsumablesTableScreen;
            }
            float rows=listBaseline+height-baseline;
            if(adaptiveContent!=null) {
                // The fitted content includes world dividers and the default diet row.
                // Its measured height is independent of the vertical viewport.
                lastContentHeight=adaptiveContent.rect.height;
                rows=Mathf.Min(rows,lastContentHeight>0?Mathf.Ceil(lastContentHeight):listBaseline);
                height=baseline-listBaseline+rows;
            }
            listSize.minHeight=rows;
            listSize.preferredHeight=rows;
            var group=listPanel.parent.GetComponent<VerticalLayoutGroup>();
            if((group==null || !group.childControlHeight) && listPanel.anchorMin.y==listPanel.anchorMax.y &&
                Mathf.Abs(listPanel.rect.height-rows)>.5f) listPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,rows);
            return height;
        }
        void LateUpdate() {
            // Rows can finish layout after OnShow, or change while the window stays open.
            if(adaptiveContent!=null && !Mathf.Approximately(adaptiveContent.rect.height,lastContentHeight))
                RefreshSize();
            if(diet==null) return;
            // The native food header resets its border to a fixed height on every
            // row rebuild. Align the bottom with the resized list, keeping its top.
            if(foodBorder==null) {
                var head=diet.rows.Find(r=>r!=null && r.rowType==TableRow.RowType.Header);
                if(head==null) return;
                foodBorder=head.transform.Find("Border") as RectTransform;
                if(foodBorder==null) return;
                foodBorderHeight=0;
            }
            if(foodBorderHeight<=0 && transform.lossyScale.y>0) {
                // The list's layout group can still report its previous height
                // until the next canvas rebuild. The screen has already resized.
                var panel=(RectTransform)transform;
                var bottom=panel.TransformPoint(0,panel.rect.yMin+1f,0);
                foodBorderHeight=foodBorder.rect.yMax-foodBorder.InverseTransformPoint(bottom).y;
            }
            if(foodBorderHeight>0 && Mathf.Abs(foodBorder.rect.height-foodBorderHeight)>.5f)
                foodBorder.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,foodBorderHeight);
        }
        void OnRectTransformDimensionsChange() {
            if(initialized && !changing && isActiveAndEnabled) RefreshSize();
        }
        void OnEnable() { if(initialized) RefreshSize(); }
        internal void RefreshSize() {
            if(changing || !isActiveAndEnabled) return;
            var canvas=GetComponentInParent<Canvas>();
            if(canvas==null) return;
            var bounds=canvas.rootCanvas.transform as RectTransform;
            var own=transform as RectTransform;
            var fitter=GetComponent<ContentSizeFitter>();
            if(bounds==null || own==null || fitter==null || own.parent==null) return;
            changing=true;
            try {
                if(!initialized) {
                    size=GetComponent<LayoutElement>() ?? gameObject.AddComponent<LayoutElement>();
                    baseline=Mathf.Max(410,size.preferredHeight,size.minHeight);
                    initialized=true;
                }
                // Use the parent's coordinate system during TableScreen incubation
                // (the native screen starts at zero scale).
                float top=bounds.InverseTransformPoint(own.parent.TransformPoint(own.localPosition)).y;
                float available=top-bounds.rect.yMin-108;
                if(available<=0 || top>bounds.rect.yMax+1) available=bounds.rect.height-225;
                float target=FitList(Mathf.Max(baseline,Mathf.Floor(available)));
                foodBorderHeight=0;
                if(fitter.verticalFit==ContentSizeFitter.FitMode.MinSize) size.minHeight=target;
                else size.preferredHeight=target;
                if(fitter.verticalFit==ContentSizeFitter.FitMode.Unconstrained && Mathf.Abs(own.rect.height-target)>.5f)
                    own.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,target);
            } finally { changing=false; }
        }
    }
}


