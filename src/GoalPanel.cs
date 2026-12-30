using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static class GoalPanel {
        internal static void Install(Harmony h) {
            h.Patch(AccessTools.DeclaredMethod(typeof(TelepadSideScreen),"BuildVictoryConditions"),
                postfix:new HarmonyMethod(typeof(GoalPanel),"Build"));
        }
        static void Build(GameObject ___victoryConditionsContainer) {
            if(___victoryConditionsContainer==null) return;
            var content=(RectTransform)___victoryConditionsContainer.transform;
            var existing=content.parent.GetComponent<ScrollRect>();
            if(existing!=null && existing.content==content) return;
            int index=content.GetSiblingIndex();
            var viewport=Controls.Rect(content.parent,"OO-Goals",0,0,content.rect.width,260);
            viewport.SetSiblingIndex(index);
            var layout=viewport.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight=260; layout.minHeight=160; layout.flexibleHeight=0;
            layout.flexibleWidth=1;
            Controls.Paint(viewport,Color.clear,false,true).raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            content.SetParent(viewport,false);
            content.anchorMin=new Vector2(0,1); content.anchorMax=Vector2.one;
            content.pivot=new Vector2(.5f,1); content.sizeDelta=Vector2.zero; content.anchoredPosition=Vector2.zero;
            var fit=content.gameObject.AddOrGet<ContentSizeFitter>();
            fit.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content=content; scroll.viewport=viewport;
            scroll.horizontal=false; scroll.vertical=true; scroll.scrollSensitivity=44;
            scroll.movementType=ScrollRect.MovementType.Clamped; scroll.inertia=false;
        }
    }
}
