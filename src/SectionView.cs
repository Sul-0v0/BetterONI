using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    internal static class SectionView {
        static Sprite brand,qualityIcon,dataIcon,adjustmentDot;

        // Cache the small embedded images across window opens. The button under
        // the image owns the entire hit area, including the transparent pixels.
        static void Glyph(Transform parent,string name,ref Sprite sprite,int x,int y,int size) {
            if(sprite==null) {
                using(var stream=typeof(SectionView).Assembly.GetManifestResourceStream("OxygenOptional."+name+".png")) {
                    if(stream==null) return;
                    var bytes=new System.IO.BinaryReader(stream).ReadBytes((int)stream.Length);
                    var texture=new Texture2D(2,2,TextureFormat.RGBA32,true);
                    texture.name=name;
                    texture.wrapMode=TextureWrapMode.Clamp;
                    texture.filterMode=FilterMode.Trilinear;
                    texture.hideFlags=HideFlags.HideAndDontSave;
                    if(!ImageConversion.LoadImage(texture,bytes,true)) {
                        Object.Destroy(texture);
                        return;
                    }
                    sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                        Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                    sprite.name=name;
                    sprite.hideFlags=HideFlags.HideAndDontSave;
                }
            }
            var image=Controls.Paint(Controls.Rect(parent,name,x,y,size,size),Controls.Label,false,true);
            image.sprite=sprite;
        }
        internal static void Brand(Controls ui,Transform panel) {
            Glyph(panel,"BrandIcon",ref brand,17,13,30);
            ui.Text(panel,Entry.DisplayName,53,1,124,52,19.5f,Controls.Title,true);
        }

        internal static void SectionIcon(Transform parent,bool quality,int x,int y,int size) {
            if(quality) Glyph(parent,"QualityIcon",ref qualityIcon,x,y,size);
            else Glyph(parent,"DataIcon",ref dataIcon,x,y,size);
        }

        internal static Button Tab(Controls ui,Transform parent,bool quality,System.Action click) {
            var b=ui.Button(parent,quality?"QualitySection":"DataSection","",quality?16:171,67,148,42,Controls.Unselected,click,tone:ButtonTone.Section);
            var p=b.transform;
            SectionIcon(p,quality,16,9,24);
            ui.Text(p,quality?Option.QualityTitle:Option.DataTitle,49,0,92,42,18,Controls.Label,true);
            return b;
        }

        // One tinted disk keeps the black rim concentric at fractional UI scales.
        // At 1x: 9 units of green, a 1.5-unit rim, and 1 transparent unit on each side.
        static Sprite hollow;
        static Sprite OutlinedDot(bool ring=false) {
            if(ring?hollow!=null:adjustmentDot!=null) return ring?hollow:adjustmentDot;
            const int size=56;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true);
            tex.name="OO adjustment dot";
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Trilinear;
            tex.hideFlags=HideFlags.HideAndDontSave;
            for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
                float dx=x+.5f-size/2, dy=y+.5f-size/2;
                float distance=Mathf.Sqrt(dx*dx+dy*dy);
                float fill=Mathf.Clamp01(18.5f-distance);
                tex.SetPixel(x,y,new Color(fill,fill,fill,Mathf.Clamp01(24.5f-distance)*(ring?Mathf.Clamp01(distance-9.5f):1)));
            }
            tex.Apply(true,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            sprite.hideFlags=HideFlags.HideAndDontSave;
            if(ring) hollow=sprite; else adjustmentDot=sprite;
            return sprite;
        }
        internal static void Mark(Image image,bool original) {
            image.sprite=OutlinedDot(original);
            image.color=original?Controls.RGB(156,199,252):Controls.Adjusted;
        }
        internal static GameObject AdjustmentMark(Button button) {
            var dot=Controls.Box(button.transform,"AdjustmentMark",-18,-4,14,14,Controls.Adjusted);
            dot.sprite=OutlinedDot();
            dot.preserveAspect=true;
            var rt=dot.rectTransform;
            rt.anchorMin=rt.anchorMax=Vector2.one;
            dot.gameObject.SetActive(false);
            return dot.gameObject;
        }

        // Keep the two original 49-unit glyphs proportional in the compact rows.
        internal static void TextTile(Controls ui,Transform card,float x,float y,float size,bool language) {
            var tile=Controls.Panel(card,"FeatureIcon",x,y,49,49,Controls.Inset).transform.parent;
            tile.localScale=Vector3.one*(size/49f);
            if(!language) {
                Controls.Line(tile,24.5f,14.5f,12,3,0,Controls.Light);
                Controls.Box(tile,"Weight",10,18.5f,29,20,Controls.Rose);
                ui.Text(tile,"kg",10,17.5f,29,20,14,Controls.Title,true,TextAlignmentOptions.Center);
                return;
            }
            var back=Controls.Panel(tile,"English",19,18,25,26,Controls.Neutral).transform.parent;
            ui.Text(back,"A",0,0,25,26,16,Controls.Label,true,TextAlignmentOptions.Center);
            var front=Controls.Panel(tile,"Chinese",5,5,27,27,Controls.Rose).transform.parent;
            ui.Text(front,"文",0,0,27,27,16,Controls.Label,true,TextAlignmentOptions.Center);
        }

        internal sealed class FeatureSwitch {
            readonly TextMeshProUGUI label;
            readonly Image track;
            readonly RectTransform knob;
            readonly float knobLeft;
            readonly string caption;
            internal FeatureSwitch(Controls ui,Transform parent,System.Action toggle,bool inactive,string caption=null,float centerY=35,int labelLeft=550) {
                this.caption=caption;
                float half=caption==null?Mathf.Min(27,centerY):27;
                var hit=caption==null?Controls.Rect(parent,"Toggle",labelLeft,centerY-half,696-labelLeft,half*2):
                    Controls.Rect(parent,"Bypass",465,0,166,54);
                Controls.Paint(hit,Color.clear,false,true).raycastTarget=true;
                // Anchor the switch to the right edge independently of label width.
                int trackLeft=caption==null?634-labelLeft:104;
                label=ui.Text(hit,"",0,0,trackLeft-11,half*2,16,Controls.Light,true,TextAlignmentOptions.Right);
                track=Controls.Panel(hit,"Switch",trackLeft,half-16,58,32,Controls.Neutral);
                knobLeft=trackLeft+5;
                var handle=Controls.Box(hit,"Knob",knobLeft,half-11,22,22,Controls.White);
                Controls.SettingsCorners(handle,4);
                knob=handle.rectTransform;
                var button=hit.gameObject.AddComponent<Button>();
                Controls.FocusStyle(button,track);
                button.interactable=!inactive;
                button.onClick.AddListener(delegate { toggle(); });
            }
            internal void Set(bool on) {
                Set(on,on?Controls.Success:Controls.Secondary);
            }
            // The track represents on/off. Label color represents a change from the default.
            internal void Set(bool on,Color ink,string text=null) {
                label.text=text??caption??(on?"已开启":"已关闭");
                label.color=ink;
                knob.anchoredPosition=new Vector2(knobLeft+(on?26:0),knob.anchoredPosition.y);
                track.color=on?Controls.Mint:Controls.Neutral;
            }
            internal void Mixed(string text,Color ink) {
                label.text=text;
                label.color=ink;
                knob.anchoredPosition=new Vector2(knobLeft+13,knob.anchoredPosition.y);
                track.color=Controls.Neutral;
            }
        }

        // Short excerpts let players judge the correction without changing their language.
        internal static readonly string[][] Samples={
            new[]{"二氧化碳泉","滚烫的液态二氧化碳","低温的液态二氧化碳"},
            new[]{"蓄电池","电力泄漏","电池自放电"},
            new[]{"沙盒笔刷","噪声A","噪声 A · 疏密"},
            new[]{"接合板说明","高负荷电线","高负荷导线"}
        };
    }
}
