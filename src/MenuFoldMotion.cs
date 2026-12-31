using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    public sealed partial class OptionsWindow {
        // Layout the target page once. Interpolate its card edges, never the
        // text or the controls themselves. The viewport still owns scrolling.
        struct FoldFrame {
            internal RectTransform Card;
            internal float Height,Delta,Top,Offset;
            internal RectMask2D Clip;
            internal RectTransform Arrow;
            internal bool Opening;
        }
        readonly List<FoldFrame> foldsInMotion=new List<FoldFrame>();
        readonly List<GameObject> priorRows=new List<GameObject>();
        readonly List<GameObject> closingRows=new List<GameObject>();
        Coroutine revealRoutine;
        float revealFrom,revealTo,revealScroll,revealHeight,revealDelta;

        void CaptureFolds() {
            revealFrom=list.content.anchoredPosition.y;
            foldsInMotion.Clear();
            priorRows.Clear();
            foreach(RectTransform root in list.content) {
                if(!root.gameObject.activeSelf) continue;
                foldsInMotion.Add(new FoldFrame { Card=root, Height=root.sizeDelta.y, Top=-root.anchoredPosition.y });
                if(root.Find("Fold")==null) continue;
                foreach(RectTransform row in root)
                    if(row.gameObject.activeSelf && -row.anchoredPosition.y>=OptionLayout.BuildingHeader &&
                       row.sizeDelta.x>=680) priorRows.Add(row.gameObject);
            }
        }

        void StartReveal() {
            foldsInMotion.Sort((a,b)=>a.Top.CompareTo(b.Top));
            revealDelta=0;
            bool changed=false;
            for(int i=0;i<foldsInMotion.Count;i++) {
                var f=foldsInMotion[i];
                var rt=f.Card;
                f.Top=-rt.anchoredPosition.y;
                f.Offset=revealDelta;
                float before=f.Height;
                f.Height=rt.sizeDelta.y;
                if(before!=f.Height && preferences.For(rt.name.StartsWith("Quality-",StringComparison.Ordinal)).Animate) {
                    f.Delta=before-f.Height;
                    revealDelta+=f.Delta;
                    changed=true;
                    f.Opening=f.Delta<0;
                    f.Clip=rt.GetComponent<RectMask2D>()??rt.gameObject.AddComponent<RectMask2D>();
                    f.Clip.enabled=true;
                    f.Arrow=rt.Find("Fold/Chevron") as RectTransform;
                }
                foldsInMotion[i]=f;
            }
            if(!changed) { priorRows.Clear(); foldsInMotion.Clear(); return; }
            // A closing panel must keep just the rows actually visible before
            // the click, not cached editors from a different filtered list.
            foreach(var row in priorRows) {
                if(row.activeSelf) continue;
                var clip=row.transform.parent.GetComponent<RectMask2D>();
                if(clip==null || !clip.enabled) continue;
                closingRows.Add(row);
                row.SetActive(true);
            }
            priorRows.Clear();
            revealTo=list.content.anchoredPosition.y;
            revealRoutine=StartCoroutine(RevealRows());
        }
        void SetFoldProgress(float t) {
            float rest=1-t;
            foreach(var f in foldsInMotion) {
                if(f.Offset!=0) f.Card.anchoredPosition=new Vector2(16,-(f.Top+rest*f.Offset));
                if(f.Delta==0) continue;
                f.Card.sizeDelta=new Vector2(f.Card.sizeDelta.x,f.Height+rest*f.Delta);
                if(f.Arrow!=null) f.Arrow.localRotation=Quaternion.Euler(0,0,180*(f.Opening?t:rest));
            }
            float h=Mathf.Max(ListHeight,revealHeight+revealDelta*rest);
            list.content.sizeDelta=new Vector2(744,h);
            revealScroll=Mathf.Clamp(Mathf.Lerp(revealFrom,revealTo,t),0,h-ListHeight);
            list.content.anchoredPosition=new Vector2(0,revealScroll);
        }
        IEnumerator RevealRows() {
            float elapsed=0;
            const float duration=.26f;
            while(elapsed<duration) {
                float t=elapsed/duration;
                SetFoldProgress(t*t*(3-2*t));
                yield return null;
                if(Mathf.Abs(list.content.anchoredPosition.y-revealScroll)>1f) break;
                elapsed+=Mathf.Min(.05f,Time.unscaledDeltaTime);
            }
            EndReveal();
        }
        void FinishReveal() {
            if(revealRoutine==null) return;
            StopCoroutine(revealRoutine);
            EndReveal();
        }
        void EndReveal() {
            revealRoutine=null;
            float scroll=list.content.anchoredPosition.y;
            bool moved=Mathf.Abs(scroll-revealScroll)>1f;
            SetFoldProgress(1);
            foreach(var row in closingRows) row.SetActive(false);
            foreach(var f in foldsInMotion) if(f.Clip!=null) f.Clip.enabled=false;
            if(moved) PositionList(scroll);
            closingRows.Clear();
            foldsInMotion.Clear();
        }
    }
}
