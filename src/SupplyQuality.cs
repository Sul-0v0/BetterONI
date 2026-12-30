using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    internal static partial class SupplyQuality {
        internal static void Install(Harmony h, Settings s) {
            if(s.Get("AutoCompost")==1) Entry.Attempt("AutoCompost", delegate {
                Postfix(h, typeof(EntityTemplates), "CreateAndRegisterCompostableFromPrefab", "AddCompostItem");
                Postfix(h, typeof(CompostConfig), "DoPostConfigureComplete", "AddPile");
            });
            if(s.Get("EmptyBottles")==1) Entry.Attempt("EmptyBottles", delegate {
                Postfix(h, typeof(Dumpable), "OnRefreshUserMenu", "BottleMenu");
            });
        }

        static void Postfix(Harmony h, Type t, string name, string after) {
            var method=AccessTools.DeclaredMethod(t,name);
            if(method==null) throw new MissingMethodException(t.FullName,name);
            h.Patch(method,postfix:new HarmonyMethod(typeof(SupplyQuality),after));
        }

        internal static void ActionButton(Component owner,string icon,string label,string help,System.Action action) {
            Game.Instance.userMenu.AddButton(owner.gameObject,
                new KIconButtonMenu.ButtonInfo(icon,label,delegate {
                    if(owner!=null) Entry.Attempt(label,action);
                },tooltipText:help),1f);
        }
    }

    // All edits stay on a temporary modal canvas until the player confirms.
    // Store no process-wide references to colony objects after closing it.
    public sealed class SupplyDialog : KScreen {
        const int Width=546;
        internal Controls ui;
        internal RectTransform body;
        int height;
        int bottom { get { return height-54; } }

        internal static void Show(string title,int h,System.Action<SupplyDialog> render) {
            var parent=GameScreenManager.Instance.ssOverlayCanvas.transform;
            var rt=Controls.Rect(parent,"OO-Supply",0,0,0,0);
            rt.gameObject.SetActive(false);
            SupplyDialog dialog=null;
            try {
                Controls.Stretch(rt);
                Controls.Paint(rt,new Color(.03f,.04f,.08f,.7f),false,true).raycastTarget=true;
                var font=DetailsScreen.Instance.GetComponentInChildren<LocText>(true);
                dialog=rt.gameObject.AddComponent<SupplyDialog>();
                dialog.activateOnSpawn=false;
                dialog.fadeIn=false;
                dialog.ConsumeMouseScroll=true;
                dialog.ui=new Controls(font!=null?font.font:TMP_Settings.defaultFontAsset);
                dialog.height=h;
                dialog.body=Controls.Rect(rt,"Dialog",0,0,Width,h);
                var b=dialog.body;
                b.anchorMin=b.anchorMax=b.pivot=Vector2.one*.5f;
                b.anchoredPosition=Vector2.zero;
                Controls.Panel(b,"Frame",0,0,Width,h,Controls.Slate,3);
                Controls.Box(b,"Title",3,3,Width-6,46,Controls.Heading);
                Controls.Box(b,"Bar",3,h-65,Width-6,62,Controls.Footer);
                dialog.Line(title,18,6,Width-36,Controls.Title,19,true);
                dialog.Btn("取消",16,98,Controls.Neutral,dialog.Deactivate);
                render(dialog);
                dialog.Activate();
                dialog.Fit();
            } catch {
                if(dialog!=null && dialog.IsActive()) dialog.Deactivate();
                else UnityEngine.Object.Destroy(rt.gameObject);
                throw;
            }
        }
        internal TextMeshProUGUI Line(string text,int x,int y,int w,Color color,int size=16,bool bold=false) {
            var t=ui.Text(body,text,x,y,w,38,size,color,bold);
            t.enableAutoSizing=true; t.fontSizeMin=12; t.fontSizeMax=size;
            t.overflowMode=TextOverflowModes.Ellipsis;
            return t;
        }
        internal Button Btn(string text,int x,int w,Color color,System.Action action,int y=-1) {
            return ui.Button(body,"OO-"+text,text,x,y<0?bottom:y,w,40,color,delegate {
                Entry.Attempt(text,action);
            });
        }
        internal void Pages(int count,int perPage,int y,System.Action<int> display) {
            int index=0, last=Math.Max(0,(count-1)/perPage);
            var page=Line("",230,y,92,Controls.Light);
            page.alignment=TextAlignmentOptions.Center;
            System.Action refresh=null;
            var back=Btn("上一页",124,100,Controls.Neutral,delegate { --index; refresh(); },y);
            var next=Btn("下一页",328,100,Controls.Neutral,delegate { ++index; refresh(); },y);
            refresh=delegate {
                back.interactable=index>0; next.interactable=index<last;
                page.text=(index+1)+" / "+(last+1);
                display(index*perPage);
            };
            refresh();
        }
        public override bool IsModal() { return true; }
        public override float GetSortKey() { return MODAL_SCREEN_SORT_KEY+1; }
        public override void OnKeyDown(KButtonEvent e) {
            if(!e.Consumed && e.TryConsume(global::Action.Escape)) Deactivate();
            e.Consumed=true;
        }
        public override void OnKeyUp(KButtonEvent e) { e.Consumed=true; }
        void OnRectTransformDimensionsChange() { if(body!=null) Fit(); }
        void Fit() {
            Rect r=((RectTransform)transform).rect;
            if(r.width>24 && r.height>24)
                body.localScale=Vector3.one*Mathf.Min(1,(r.width-24)/Width,(r.height-24)/height);
        }
    }
}



