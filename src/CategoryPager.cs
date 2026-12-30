using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // One fixed control at the end of the category row. Paging never moves
    // the arrows or changes the space available for the settings list.
    internal sealed class CategoryPager {
        const int Width=OptionLayout.PagerWidth, ArrowWidth=OptionLayout.ArrowWidth;
        const int Height=40;
        readonly Transform frame;
        readonly TextMeshProUGUI counter;
        readonly Button previous, next;
        readonly GameObject previousMark, nextMark;

        internal CategoryPager(Controls ui,Transform parent,System.Action<int> step) {
            frame=Controls.Panel(parent,"CategoryPager",OptionLayout.PagerX,OptionLayout.CategoryTop,
                Width,Height,Controls.Inset).transform.parent;
            previous=Arrow("PrevCategories",0,-1,step);
            next=Arrow("NextCategories",Width-ArrowWidth,1,step);
            previousMark=SectionView.AdjustmentMark(previous);
            nextMark=SectionView.AdjustmentMark(next);
            counter=ui.Text(frame,"",ArrowWidth,0,Width-2*ArrowWidth,Height,16,Controls.Label,
                true,TextAlignmentOptions.Center);
            counter.enableAutoSizing=true;
            counter.fontSizeMin=11;
            counter.fontSizeMax=16;
        }

        Button Arrow(string name,int x,int sign,System.Action<int> step) {
            var hit=Controls.Rect(frame,name,x,0,ArrowWidth,Height);
            Controls.Paint(hit,Color.clear,false,true).raycastTarget=true;
            var face=Controls.Box(hit,"Face",2,2,ArrowWidth-4,Height-4,Controls.Neutral);
            float center=ArrowWidth*.5f;
            Controls.Line(hit,center,Height/2-3,10,2,-sign*45,Controls.Label);
            Controls.Line(hit,center,Height/2+3,10,2, sign*45,Controls.Label);
            var button=hit.gameObject.AddComponent<Button>();
            Controls.FocusStyle(button,face);
            NativeUI.Click(button);
            hit.gameObject.AddComponent<CanvasGroup>();
            button.onClick.AddListener(delegate { step(sign); });
            return button;
        }

        static void SetEnabled(Button arrow,bool enabled) {
            arrow.interactable=enabled;
            arrow.GetComponent<CanvasGroup>().alpha=enabled?1f:.32f;
        }
        internal void Show(CategoryNavigation nav,bool changedBefore,bool changedAfter) {
            frame.gameObject.SetActive(nav.StripCount>1);
            if(nav.StripCount<=1) return;
            SetEnabled(previous,nav.HasPrevious);
            SetEnabled(next,nav.HasNext);
            previousMark.SetActive(nav.HasPrevious && changedBefore);
            nextMark.SetActive(nav.HasNext && changedAfter);
            counter.text=(nav.StripIndex+1)+" / "+nav.StripCount;
        }
    }
}
