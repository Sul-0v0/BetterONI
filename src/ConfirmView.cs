using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // Keep confirmations inside the current KScreen so the active category,
    // search, scroll offset and pending edits all survive a safe dismissal.
    internal sealed class ConfirmView {
        readonly GameObject overlay;
        readonly TextMeshProUGUI title, body, detail, note, stay, accept;
        readonly Button[] choices=new Button[4];
        readonly Button stayButton, acceptButton;
        System.Action action;
        System.Action<bool?,string> resetScope;
        string currentCategory;
        bool currentQuality;
        internal bool Visible { get { return overlay.activeSelf; } }

        internal ConfirmView(Controls ui, Transform panel) {
            var shade=Controls.Rect(panel,"Confirm",0,0,0,0);
            overlay=shade.gameObject;
            Controls.Stretch(shade);
            Controls.Paint(shade,new Color(.032f,.047f,.098f,.72f),false,true).raycastTarget=true;
            const int width=520, height=258;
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
            title=ui.Text(frame,"",53,2,width-118,46,19,Controls.Title,true);
            body=ui.Text(frame,"",22,56,width-44,37,17,Controls.Title);
            body.enableAutoSizing=true; body.fontSizeMin=14; body.fontSizeMax=17;
            detail=ui.Text(frame,"",22,98,width-44,35,15,Controls.Light);
            note=ui.Text(frame,"",22,141,width-44,35,15,Controls.Tip);
            Controls.Box(frame,"Footer",3,191,width-6,64,Controls.Footer);
            Controls.Line(frame,width/2,191,width-6,2,0,Controls.Black);
            stayButton=ui.Button(frame,"Stay"," ",218,204,133,38,Controls.Neutral,Back);
            stay=stayButton.GetComponentInChildren<TextMeshProUGUI>(true);
            acceptButton=ui.Button(frame,"Accept"," ",363,204,137,38,Controls.Rose,Accept);
            accept=acceptButton.GetComponentInChildren<TextMeshProUGUI>(true);
            ui.Button(frame,"Close","×",width-51,9,38,34,Controls.Neutral,Dismiss,21);
            string[] names={" ",Option.QualityTitle,Option.DataTitle,"所有设置"};
            for(int i=0;i<choices.Length;i++) {
                int index=i;
                // The scope ID is also used by Select. Lay the two sections
                // out underneath the current category and the global action.
                int x=i==2 || i==3?266:20;
                bool section=i==1 || i==2;
                choices[i]=ui.Button(frame,"Scope"+i,names[i],x,section?142:96,234,39,Controls.Neutral,delegate{ Select(index); });
                if(section) SectionView.SectionIcon(choices[i].transform,i==1,54,9,21);
                choices[i].gameObject.SetActive(false);
            }
            overlay.SetActive(false);
        }
        internal void Choose(string category,bool quality,System.Action<bool?,string> reset) {
            currentCategory=category;
            currentQuality=quality;
            resetScope=reset;
            ShowChoices();
        }
        void ShowChoices() {
            title.text=MenuText.T("恢复默认设置");
            body.text=MenuText.T("请选择还原范围，下一步确认后才会修改。");
            detail.text=note.text="";
            stay.text=MenuText.T("继续编辑");
            bool hasCategory=currentCategory!=null;
            if(hasCategory) {
                var label=choices[0].GetComponentInChildren<TextMeshProUGUI>(true);
                label.richText=true;
                label.text=MenuText.T("当前分类：<color=#72E399>"+currentCategory+"</color>");
            }
            for(int i=0;i<choices.Length;i++) choices[i].gameObject.SetActive(i!=0 || hasCategory);
            var all=(RectTransform)choices[3].transform;
            all.sizeDelta=new Vector2(hasCategory?234:480,39);
            all.anchoredPosition=new Vector2(hasCategory?266:20,-96);
            Show(null);
        }
        void Select(int index) {
            bool? section=index==3?(bool?)null:index==0?currentQuality:index==1;
            string category=index==0?currentCategory:null;
            var apply=resetScope;
            string scope=section.HasValue?"「"+(section.Value?Option.QualityTitle:Option.DataTitle)+"」":"两个板块";
            if(category!=null) scope+="下的「"+category+"」分类";
            title.text=MenuText.T("确认恢复默认设置？");
            body.text=MenuText.T("将"+scope+"中的设置恢复为默认值。");
            detail.text=MenuText.T("仅修改本次草稿，点击「保存设置」后才会保存。");
            note.text=MenuText.T("所选范围内如有隐藏的扩展包设置，也会一并还原。");
            stay.text=MenuText.T("返回选择");
            accept.text=MenuText.T("确认还原");
            Show(delegate { apply(section,category); });
        }
        internal void ShowUndo(int count,System.Action undo) {
            title.text=MenuText.T("撤销本次修改？");
            body.text=MenuText.T(count>0?"将放弃 "+count+" 项未保存的修改，恢复到上次保存的设置。":
                "将放弃未保存的输入，恢复到上次保存的设置。");
            if(MenuText.English && count==1) body.text="Discard this change and restore your saved settings?";
            detail.text=MenuText.T("此操作同时影响生活质量和规则调整两个板块。");
            note.text=MenuText.T("切换分类或使用筛选时，未显示的修改也会撤销。");
            stay.text=MenuText.T("继续编辑");
            accept.text=MenuText.T("确认撤销");
            Show(undo);
        }
        internal void ShowClose(System.Action discard) {
            title.text=MenuText.T("尚未保存");
            body.text=MenuText.T("确定要放弃所有未保存的修改并关闭设置吗？");
            detail.text=MenuText.T("选择「继续编辑」可返回设置，保留本次修改。");
            note.text=MenuText.T("已保存的设置不受影响。");
            stay.text=MenuText.T("继续编辑");
            accept.text=MenuText.T("放弃并关闭");
            Show(discard);
        }
        void Show(System.Action apply) {
            action=apply;
            if(apply!=null) foreach(var b in choices) b.gameObject.SetActive(false);
            acceptButton.gameObject.SetActive(apply!=null);
            ((RectTransform)stayButton.transform).anchoredPosition=new Vector2(apply==null?367:218,-204);
            overlay.transform.SetAsLastSibling();
            overlay.SetActive(true);
        }
        void Back() {
            if(action!=null && resetScope!=null) ShowChoices();
            else Dismiss();
        }
        internal void Dismiss() {
            action=null;
            resetScope=null;
            overlay.SetActive(false);
        }
        void Accept() {
            var callback=action;
            Dismiss();
            if(callback!=null) callback();
        }
    }
}
