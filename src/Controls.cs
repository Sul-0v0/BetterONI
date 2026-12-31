using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    internal sealed class OptionSlider : Slider {
        readonly SliderSound sound=new SliderSound();
        internal System.Action Released;
        bool pressed;
        public override void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) {
            base.OnPointerDown(e);
            if(e.button!=UnityEngine.EventSystems.PointerEventData.InputButton.Left || !IsActive() || !IsInteractable()) return;
            pressed=true;
            sound.Start(normalizedValue);
        }
        public override void OnDrag(UnityEngine.EventSystems.PointerEventData e) {
            float before=value;
            base.OnDrag(e);
            if(pressed && (value!=before || normalizedValue==0 || normalizedValue==1)) sound.Move(normalizedValue);
        }
        public override void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) {
            base.OnPointerUp(e);
            if(!pressed || e.button!=UnityEngine.EventSystems.PointerEventData.InputButton.Left) return;
            pressed=false;
            if(!IsActive() || !IsInteractable()) return;
            if(Released!=null) Released();
            sound.End(normalizedValue);
        }
        protected override void OnDisable() { pressed=false; base.OnDisable(); }
    }

    internal enum ButtonTone { Click, Section, Toggle }

    // Core controls use simple shapes. Header icons are embedded from assets/Colony.
    internal sealed class Controls {
        static Sprite corners, circle;
        internal readonly TMP_FontAsset Font;
        // Heading, Rose and Original match the stock mod menu's title bar,
        // buttons and reorder grip respectively. Preview.ps1 reads this palette.
        internal static readonly Color
            Heading=RGB(127,61,94), Footer=RGB(24,28,41), Dialog=RGB(31,34,43),
            Slate=RGB(37,41,54), Tile=RGB(43,47,62), Card=RGB(56,61,80), Inset=RGB(28,31,42),
            Neutral=RGB(62,67,87), Rose=RGB(135,69,102), Mint=RGB(56,110,88),
            Selected=RGB(80,89,115), Unselected=RGB(35,38,51), Tab=RGB(55,60,77),
            Title=RGB(229,229,235), Label=RGB(223,225,235), Light=RGB(192,196,210), Secondary=RGB(178,184,202),
            Edge=RGB(120,130,154), Divider=RGB(88,95,117),
            Success=RGB(150,212,184), Tip=RGB(226,191,141),
            Original=RGB(199,105,152), Focus=Original, Adjusted=RGB(96,195,152),
            White=Color.white, Black=RGB(11,13,20);
        internal static Color RGB(int r,int g,int b) { return new Color32((byte)r,(byte)g,(byte)b,255); }
        readonly bool settings;
        readonly TMP_FontAsset headingFont;
        internal Controls(TMP_FontAsset font,bool settings=false) {
            this.settings=settings;
            headingFont=Font=font;
            if(!settings) return;
            // ModsScreen can supply the narrow display face used by ONI's
            // headings. Use the game's body face for labels and numerical input.
            string body=MenuText.English?"NotoSans-Regular":"NotoSansCJKsc-Regular";
            if(font!=null && font.name==body) return;
            foreach(var face in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if(face.name==body) { Font=face; break; }
        }

        static Sprite Round(bool disk) {
            if(disk && circle!=null) return circle;
            if(!disk && corners!=null) return corners;
            int n=disk?48:20;
            Texture2D tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            tex.name="OO shape"; tex.wrapMode=TextureWrapMode.Clamp; tex.hideFlags=HideFlags.HideAndDontSave;
            int r=disk?n/2:6;
            for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
                float dx=Mathf.Max(0,r-Mathf.Min(x,n-1-x)-.5f);
                float dy=Mathf.Max(0,r-Mathf.Min(y,n-1-y)-.5f);
                float a=Mathf.Clamp01(r+.5f-Mathf.Sqrt(dx*dx+dy*dy));
                tex.SetPixel(x,y,new Color(1,1,1,a));
            }
            tex.Apply(false,true);
            Sprite s=Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*(disk?0:r));
            s.hideFlags=HideFlags.HideAndDontSave;
            if (disk) circle=s; else corners=s;
            return s;
        }
        internal static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h) {
            var go=new GameObject(name,typeof(RectTransform));
            RectTransform rt=(RectTransform)go.transform;
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(x,-y); rt.sizeDelta=new Vector2(w,h);
            return rt;
        }
        internal static void Stretch(RectTransform rt,float pad=0) {
            rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one;
            rt.offsetMin=Vector2.one*pad; rt.offsetMax=Vector2.one*(-pad);
        }
        internal static Image Paint(RectTransform rt,Color color,bool disk=false,bool square=false) {
            Image img=rt.gameObject.AddComponent<Image>();
            if(disk && !square) { img.sprite=Round(true); img.type=Image.Type.Simple; }
            img.color=color; img.raycastTarget=false; return img;
        }
        internal static Image Box(Transform parent,string name,float x,float y,float w,float h,Color color,bool disk=false) {
            return Paint(Rect(parent,name,x,y,w,h),color,disk);
        }
        internal static Image Panel(Transform parent,string name,float x,float y,float w,float h,Color color,int border=2) {
            Image bg=Box(parent,name,x,y,w,h,Black);
            Image fg=Box(bg.transform,"Face",0,0,0,0,color);
            // Settings are built while inactive. In-game panels share this factory and stay square.
            if(parent!=null && parent.GetComponentInParent<OptionsWindow>(true)!=null) {
                const int radius=4;
                SettingsCorners(bg,radius);
                SettingsCorners(fg,radius-border);
            }
            Stretch(fg.rectTransform,border); return fg;
        }
        internal static void SettingsCorners(Image image,int radius) {
            if(radius<=0) return;
            image.sprite=Round(false);
            image.type=Image.Type.Sliced;
            image.pixelsPerUnitMultiplier=image.sprite.border.x/radius;
        }
        internal TextMeshProUGUI Text(Transform p,string text,float x,float y,float w,float h,float size,Color color,
                bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.Left) {
            var rt=Rect(p,"Label",x,y,w,h);
            var t=rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font=settings && MenuText.English && bold && size>=19 && headingFont!=null?headingFont:Font;
            t.fontSize=size; t.color=color; t.alignment=align;
            t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.enableAutoSizing=false; t.textWrappingMode=TextWrappingModes.NoWrap; t.richText=false; t.raycastTarget=false;
            t.overflowMode=TextOverflowModes.Overflow;
            if(settings && MenuText.English) {
                t.enableAutoSizing=true; t.fontSizeMin=Mathf.Min(size,11); t.fontSizeMax=size;
                t.overflowMode=TextOverflowModes.Ellipsis;
                text=MenuText.T(text);
            }
            t.text=text; return t;
        }
        internal static void FocusStyle(Selectable s,Graphic target) {
            s.targetGraphic=target;
            s.navigation=new Navigation{mode=Navigation.Mode.None};
            var c=s.colors; c.normalColor=White; c.highlightedColor=new Color(1.16f,1.16f,1.16f,1);
            c.pressedColor=new Color(.76f,.76f,.80f,1); c.selectedColor=White;
            c.disabledColor=new Color(.68f,.68f,.68f,.8f); c.fadeDuration=.07f; s.colors=c;
        }
        internal Button Button(Transform p,string name,string label,float x,float y,float w,float h,Color color,
                  System.Action click,float size=16,ButtonTone tone=ButtonTone.Click) {
            var face=Panel(p,name,x,y,w,h,color);
            var root=face.transform.parent;
            root.GetComponent<Image>().raycastTarget=true;
            var b=root.gameObject.AddComponent<Button>(); FocusStyle(b,face);
            // Switches sound only after the value has actually changed.
            if(tone!=ButtonTone.Toggle) NativeUI.Click(b,tone==ButtonTone.Section);
            if(label.Length>0) {
                var t=Text(root,label,0,0,w,h,size,Label,true,TextAlignmentOptions.Center);
                Stretch(t.rectTransform);
            }
            b.onClick.AddListener(delegate { click(); });
            return b;
        }
        internal TMP_InputField Number(Transform p,float x,float y,float w) {
            var input=Field(p,"Value",x,y,w,36,4,19,true);
            input.characterLimit=10;
            input.onValidateInput=delegate(string value,int pos,char ch) {
                if(ch>='0' && ch<='9') return ch;
                return (ch=='.' || ch==',') && value.IndexOf('.')<0 ? '.' : '\0';
            };
            return input;
        }
        internal TMP_InputField Search(Transform p,float x,float y,float w,float height=OptionLayout.SearchHeight) {
            var input=Field(p,"Search",x,y,w,height,30,15,false);
            input.characterLimit=64;
            var rt=input.transform;
            float mid=height*.5f;
            Box(rt,"Lens",9,mid-8,13,13,Secondary,true);
            Box(rt,"Center",11,mid-6,9,9,Inset,true);
            Line(rt,22,mid+5,8,2,-45,Secondary);
            input.placeholder=Text(input.textViewport,"搜索全部设置",0,0,w-60,height-4,15,Secondary);
            input.ForceLabelUpdate();
            return input;
        }
        TMP_InputField Field(Transform p,string name,float x,float y,float w,float h,float pad,int size,bool number) {
            var face=Panel(p,name,x,y,w,h,Inset);
            var root=face.transform.parent.gameObject;
            root.SetActive(false);
            var rim=root.GetComponent<Image>();
            rim.raycastTarget=true;
            rim.color=Edge;
            var view=Rect(root.transform,"Text Area",pad,2,w-2*pad,h-4);
            view.gameObject.AddComponent<RectMask2D>();
            var txt=Text(view,"",0,0,w-2*pad,h-4,size,Title,number,number?TextAlignmentOptions.Center:TextAlignmentOptions.Left);
            var input=root.AddComponent<TMP_InputField>();
            input.textViewport=view; input.textComponent=txt; input.fontAsset=Font; input.pointSize=size;
            input.lineType=TMP_InputField.LineType.SingleLine;
            input.contentType=TMP_InputField.ContentType.Standard; input.richText=false;
            input.onFocusSelectAll=number; input.restoreOriginalTextOnEscape=number;
            input.customCaretColor=true; input.caretColor=Focus;
            input.selectionColor=new Color(Selected.r,Selected.g,Selected.b,.75f);
            input.onSelect.AddListener(delegate(string value) { rim.color=Focus; });
            input.onDeselect.AddListener(delegate(string value) { rim.color=Edge; });
            input.onEndEdit.AddListener(delegate(string value) { rim.color=Edge; });
            FocusStyle(input,face); root.SetActive(true); return input;
        }
        internal static OptionSlider Track(Transform p,float x,float y,float w,out Image fill,bool grayWhenDisabled=false) {
            var rt=Rect(p,"Slider",x,y,w,32);
            var target=Paint(rt,Color.clear,false,true); target.raycastTarget=true;
            Box(rt,"Rail",0,10,w,12,Black);
            Box(rt,"Channel",2,12,w-4,8,Inset);
            const float start=12, end=12;
            var bar=Rect(rt,"Range",start,12,w-start-end,8);
            fill=Box(bar,"Fill",3-start,0,0,8,Original);
            fill.rectTransform.offsetMin=new Vector2(3-start,0); fill.rectTransform.offsetMax=Vector2.zero;
            var rail=Rect(rt,"Travel",start,0,w-start-end,32);
            var thumb=Box(rail,"Handle",0,0,24,24,Black);
            SettingsCorners(thumb,6);
            thumb.rectTransform.pivot=new Vector2(.5f,.5f);
            thumb.rectTransform.anchoredPosition=Vector2.zero;
            thumb.rectTransform.sizeDelta=new Vector2(24,-8);
            thumb.raycastTarget=true;
            var cap=Box(thumb.transform,"Cap",3,3,18,18,White);
            SettingsCorners(cap,3);
            var slider=rt.gameObject.AddComponent<OptionSlider>();
            slider.fillRect=fill.rectTransform; slider.handleRect=thumb.rectTransform;
            FocusStyle(slider,grayWhenDisabled?cap:thumb);
            if(grayWhenDisabled) {
                // Tint only the handle face. Keep the rim and track opaque.
                var colors=slider.colors;
                colors.disabledColor=RGB(200,200,200);
                slider.colors=colors;
            }
            return slider;
        }
        internal static void Line(Transform parent,float x,float y,float w,float h,float angle,Color color) {
            var line=Rect(parent,"Stroke",x-w/2,y-h/2,w,h);
            line.pivot=Vector2.one*.5f; line.anchoredPosition=new Vector2(x,-y);
            Paint(line,color,false,true); line.localRotation=Quaternion.Euler(0,0,angle);
        }
    }
}

