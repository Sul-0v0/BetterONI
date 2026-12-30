using UnityEngine;
using TMPro;

namespace OxygenOptional {
    // Keep confirmations inside the current KScreen so the active category,
    // search, scroll offset and pending edits all survive a safe dismissal.
    internal sealed class ConfirmView {
        readonly GameObject overlay;
        readonly TextMeshProUGUI title, body, detail, stay, accept;
        readonly UnityEngine.UI.Button[] choices=new UnityEngine.UI.Button[3];
        readonly UnityEngine.UI.Button acceptButton;
        bool choosing,armed;
        int selected;
        System.Action action;
        internal bool Visible { get { return overlay.activeSelf; } }

        internal ConfirmView(Controls ui, Transform panel) {
            var shade=Controls.Rect(panel,"Confirm",0,0,0,0);
            overlay=shade.gameObject;
            Controls.Stretch(shade);
            Controls.Paint(shade,new Color(.032f,.047f,.098f,.72f),false,true).raycastTarget=true;
            const int width=466, height=218;
            var frame=Controls.Rect(shade,"Dialog",0,0,width,height);
            frame.anchorMin=frame.anchorMax=frame.pivot=Vector2.one*.5f;
            frame.anchoredPosition=Vector2.zero;
            Controls.Box(frame,"Shadow",0,6,width,height,new Color(.035f,.045f,.075f,.72f));
            Controls.Panel(frame,"Body",0,0,width,height,Controls.Dialog,3);
            Controls.Box(frame,"TitleBar",3,3,width-6,46,Controls.Heading);
            Controls.Line(frame,width/2,50,width-6,2,0,Controls.Black);
            var gold=Controls.Tip;
            Controls.Box(frame,"Badge",19,15,22,22,gold,true);
            Controls.Box(frame,"Center",21,17,18,18,Controls.Heading,true);
            Controls.Line(frame,30,24,2,8,0,gold);
            Controls.Box(frame,"Dot",28.5f,30,3,3,gold,true);
            title=ui.Text(frame,"",53,2,396,46,19,Controls.Title,true);
            body=ui.Text(frame,"",24,60,418,54,17,Controls.Title);
            detail=ui.Text(frame,"",24,113,418,29,14,Controls.Secondary);
            Controls.Box(frame,"Footer",3,151,width-6,64,Controls.Footer);
            Controls.Line(frame,width/2,151,width-6,2,0,Controls.Black);
            stay=ui.Button(frame,"Stay"," ",94,164,133,38,Controls.Neutral,Dismiss)
                .GetComponentInChildren<TextMeshProUGUI>(true);
            accept=ui.Button(frame,"Accept"," ",239,164,133,38,Controls.Rose,Accept)
                .GetComponentInChildren<TextMeshProUGUI>(true);
            acceptButton=accept.transform.GetComponentInParent<UnityEngine.UI.Button>();
            ui.Button(frame,"Close","×",415,9,38,34,Controls.Neutral,Dismiss,21);
            string[] names={Option.QualityTitle,Option.DataTitle,"所有设置恢复默认"};
            for(int i=0;i<choices.Length;i++) {
                int index=i;
                choices[i]=ui.Button(frame,"Scope"+i,names[i],17+i*136,83,i==2?160:128,42,Controls.Neutral,delegate{ Select(index); },15);
                choices[i].gameObject.SetActive(false);
            }
            overlay.SetActive(false);
        }
        internal void ShowReset(string category,System.Action apply) {
            title.text="还原此分类";
            body.text="确认后将「"+category+"」分类中所有设置恢复成默认设置。";
            body.enableAutoSizing=true; body.fontSizeMin=13; body.fontSizeMax=17;
            detail.text="还原后需点「保存设置」。「取消」会撤销所有未保存的修改。";
            stay.text="取消"; accept.text="确认还原";
            Show(apply);
        }
        internal void Choose(System.Action<bool?> reset) {
            title.text="你准备重置哪一项？";
            stay.text="取消"; body.text=detail.text="";
            choosing=true;
            Select(-1);
            Show(delegate { reset(selected==2?(bool?)null:selected==0); });
        }
        void Select(int index) {
            selected=index; armed=false; accept.text="▶";
            acceptButton.interactable=index>=0;
            for(int i=0;i<choices.Length;i++) {
                choices[i].gameObject.SetActive(true);
                choices[i].targetGraphic.color=i==index?Controls.Mint:Controls.Neutral;
            }
        }
        internal void ShowClose(System.Action discard) {
            title.text="尚未保存";
            body.text="还有未保存的修改。仍然关闭将放弃这些修改。";
            detail.text="选择「继续」可返回设置，保留当前调整。";
            stay.text="继续";
            accept.text="仍然关闭";
            Show(discard);
        }
        void Show(System.Action apply) {
            action=apply;
            // Separate the reset action from Cancel, aligned with the scope buttons.
            var left=(RectTransform)stay.transform.parent;
            var right=(RectTransform)acceptButton.transform;
            left.sizeDelta=right.sizeDelta=new Vector2(choosing?116:133,38);
            left.anchoredPosition=new Vector2(choosing?17:94,-164);
            right.anchoredPosition=new Vector2(choosing?333:239,-164);
            overlay.transform.SetAsLastSibling();
            overlay.SetActive(true);
        }
        internal void Dismiss() {
            action=null; choosing=armed=false;
            foreach(var b in choices) b.gameObject.SetActive(false);
            acceptButton.interactable=true;
            overlay.SetActive(false);
        }
        void Accept() {
            if(choosing && selected<0) return;
            if(choosing && !armed) { armed=true; accept.text="确定修改"; return; }
            var callback=action;
            Dismiss();
            if(callback!=null) callback();
        }
    }
}
