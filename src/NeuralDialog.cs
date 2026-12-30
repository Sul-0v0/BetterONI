using System;
using System.Collections.Generic;
using Klei.AI;
using TMPro;
using UnityEngine;
using Reward=OxygenOptional.NeuralVacillator.Reward;

namespace OxygenOptional {
    // A single native modal holds a single pause reference, including when
    // multiple workers finish during the same simulation step.
    public sealed class NeuralDialog : KModalScreen {
        const int Width=562, PerPage=4;
        static NeuralDialog current;
        readonly Queue<Reward> waiting=new Queue<Reward>();
        Reward item;
        Controls ui;
        RectTransform panel;
        int page;
        bool busy;

        internal static void Open(Reward request) {
            if(current!=null && current.IsActive()) {
                if(request.Device!=null) {
                    if(current.item.Device==request.Device) return;
                    foreach(var queued in current.waiting) if(queued.Device==request.Device) return;
                }
                current.waiting.Enqueue(request);
                return;
            }
            if(SpeedControlScreen.Instance==null || KScreenManager.Instance==null || GameScreenManager.Instance==null)
                throw new InvalidOperationException("No game screen");
            var parent=GameScreenManager.Instance.ssOverlayCanvas.transform;
            var rt=Controls.Rect(parent,"OO-Neural",0,0,0,0);
            rt.gameObject.SetActive(false);
            NeuralDialog dialog=null;
            try {
                // KModalScreen.ResizeBackground centers the full-screen dimmer
                // at the parent pivot, including after a resolution change.
                rt.pivot=Vector2.one*.5f;
                Controls.Stretch(rt);
                var font=DetailsScreen.Instance==null?null:DetailsScreen.Instance.GetComponentInChildren<LocText>(true);
                dialog=rt.gameObject.AddComponent<NeuralDialog>();
                dialog.fadeIn=false;
                dialog.pause=true;
                dialog.ui=new Controls(font!=null?font.font:TMP_Settings.defaultFontAsset);
                dialog.item=request;
                request.Refresh();
                dialog.Draw();
                dialog.Activate();
                current=dialog;
            } catch {
                if(dialog!=null && dialog.IsActive()) dialog.Deactivate();
                else UnityEngine.Object.Destroy(rt.gameObject);
                throw;
            }
        }

        protected override void OnDeactivate() {
            if(current==this) current=null;
            waiting.Clear();
            base.OnDeactivate();
        }
        protected override void OnForcedCleanUp() {
            // Loading a different colony bypasses KScreen.OnCleanUp.
            if(current==this) current=null;
            waiting.Clear();
            base.OnForcedCleanUp();
        }
        public override float GetSortKey() { return MODAL_SCREEN_SORT_KEY+1; }
        public override void OnKeyDown(KButtonEvent e) {
            if(!e.Consumed && item.Resolved && (e.TryConsume(global::Action.Escape) || e.TryConsume(global::Action.DialogSubmit)))
                Next();
            e.Consumed=true;
        }
        void OnRectTransformDimensionsChange() {
            if(panel==null) return;
            var r=((RectTransform)transform).rect;
            if(r.width>24 && r.height>24)
                panel.localScale=Vector3.one*Mathf.Min(1,(r.width-24)/Width,(r.height-24)/panel.rect.height);
        }
        void Next() {
            if(busy || !item.Resolved || !IsActive()) return;
            if(waiting.Count==0) { Deactivate(); return; }
            item=waiting.Dequeue();
            page=0;
            Run(item.Refresh);
        }
        void SelectTrait(Trait trait) {
            if(!busy && !item.Resolved && IsActive()) Run(delegate { item.Grant(trait); });
        }
        void Run(System.Action action) {
            busy=true;
            try { action(); Draw(); }
            catch(Exception e) {
                Debug.LogWarning("[OxygenOptional] Vacillator dialog: "+e);
                Deactivate();
            } finally { busy=false; }
        }

        static string Plain(string s) {
            return STRINGS.UI.StripStyleFormatting(STRINGS.UI.StripLinkFormatting(s??"")).Trim();
        }
        static string NameOf(Trait trait) {
            try { return Plain(trait.GetName()); } catch(Exception) { return trait.Id; }
        }
        static string Details(Trait trait) {
            try { return Plain(trait.GetTooltip()).Replace("\n\n","\n"); }
            catch(Exception) { return Plain(trait.description); }
        }
        void Label(Transform parent,string text,int x,int y,int w,int h,int size,Color color,
                   bool bold=false,bool wrap=false,TextAlignmentOptions align=TextAlignmentOptions.Left) {
            var label=ui.Text(parent,text,x,y,w,h,size,color,bold,align);
            if(wrap) label.textWrappingMode=TextWrappingModes.Normal;
            label.enableAutoSizing=true;
            label.fontSizeMin=12;
            label.fontSizeMax=size;
            label.overflowMode=TextOverflowModes.Ellipsis;
        }
        void Draw() {
            if(panel!=null) {
                panel.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(panel.gameObject);
            }
            int count=item.Choices.Count;
            page=Math.Min(page,Math.Max(0,(count-1)/PerPage));
            bool result=item.Resolved;
            int h=result?322:180+Math.Min(PerPage,count)*80;
            panel=Controls.Rect(transform,result?"Result":"Choices",0,0,Width,h);
            panel.anchorMin=panel.anchorMax=panel.pivot=Vector2.one*.5f;
            panel.anchoredPosition=Vector2.zero;
            Controls.Panel(panel,"Frame",0,0,Width,h,Controls.Slate,3);
            Controls.Box(panel,"Title",3,3,Width-6,47,Controls.Heading);
            Label(panel,result?"神经振荡结果":"神经振荡完成",20,5,330,42,21,Controls.Title,true);
            Controls.Box(panel,"Pause",Width-109,19,4,15,Controls.Label);
            Controls.Box(panel,"Pause",Width-101,19,4,15,Controls.Label);
            Label(panel,"已暂停",Width-86,5,70,42,15,Controls.Label);
            var name=item.Worker==null?"复制人":Plain(item.Worker.GetProperName());
            Controls.Box(panel,"Bar",3,h-66,Width-6,63,Controls.Footer);
            if(result) {
                Controls.Panel(panel,"ResultCard",18,66,Width-36,173,Controls.Card);
                QualityIcons.Tile(panel,"NeuralVacillator",33,78,77);
                Label(panel,name,125,79,398,32,19,Controls.Light,true);
                var trait=item.Received;
                Label(panel,trait==null?"未获得新特质":"获得特质　"+NameOf(trait),125,113,400,39,
                    23,trait==null?Controls.Tip:Controls.Success,true);
                Controls.Box(panel,"Line",36,160,Width-72,1,Controls.Divider);
                Label(panel,trait==null?item.Message:Details(trait),37,165,Width-74,66,17,Controls.Label,false,true);
                ui.Button(panel,"Confirm",waiting.Count==0?"确定":"下一位",Width-156,h-54,137,40,Controls.Rose,Next);
            } else {
                Label(panel,"为 "+name+" 选择一项新特质",21,52,Width-42,47,18,Controls.Title,true);
                for(int i=0;i<PerPage && page*PerPage+i<count;i++) {
                    var trait=item.Choices[page*PerPage+i];
                    var card=ui.Button(panel,"Choose-"+trait.Id,"",18,101+i*80,Width-36,73,Controls.Card,
                        delegate { SelectTrait(trait); }).transform;
                    Controls.Box(card,"Mark",3,4,4,65,Controls.Adjusted);
                    Label(card,NameOf(trait),20,4,440,28,18,Controls.Success,true);
                    Label(card,Details(trait),20,31,460,38,15,Controls.Label,false,true);
                    Controls.Line(card,501,33,11,2,-45,Controls.Light);
                    Controls.Line(card,501,40,11,2,45,Controls.Light);
                }
                if(count>PerPage) {
                    ui.Button(panel,"Back","上一页",18,h-54,86,40,Controls.Neutral,
                        delegate { Run(delegate { page--; }); }).interactable=page>0;
                    Label(panel,(page+1)+" / "+((count+PerPage-1)/PerPage),108,h-54,78,40,16,Controls.Label,
                        false,false,TextAlignmentOptions.Center);
                    ui.Button(panel,"More","下一页",190,h-54,86,40,Controls.Neutral,
                        delegate { Run(delegate { page++; }); }).interactable=(page+1)*PerPage<count;
                }
                ui.Button(panel,"Random","随机选择",Width-156,h-54,137,40,Controls.Rose,
                    delegate { SelectTrait(null); });
            }
            OnRectTransformDimensionsChange();
        }
    }
}
