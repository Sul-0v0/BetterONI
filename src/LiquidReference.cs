using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace OxygenOptional {
    // Two stills from the project's four-pool comparison. No world or renderer
    // is needed. Their lifetime is limited to the guide, even on screen teardown.
    internal sealed class LiquidReference : MonoBehaviour,IPointerDownHandler,IDragHandler {
        Texture2D latest,classic;
        RectTransform scene;
        OptionSlider slider;
        public void OnPointerDown(PointerEventData e) { OnDrag(e); }
        public void OnDrag(PointerEventData e) {
            Vector2 local;
            if(scene==null || e.button!=PointerEventData.InputButton.Left ||
                !RectTransformUtility.RectangleContainsScreenPoint(scene,e.pressPosition,e.pressEventCamera) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(scene,e.position,e.pressEventCamera,out local)) return;
            slider.normalizedValue=Mathf.Clamp01(local.x/scene.rect.width);
        }
        static Texture2D Load(string name) {
            using(var stream=typeof(LiquidReference).Assembly.GetManifestResourceStream("OxygenOptional."+name+".png")) {
                if(stream==null) return null;
                var bytes=new System.IO.BinaryReader(stream).ReadBytes((int)stream.Length);
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
                tex.wrapMode=TextureWrapMode.Clamp;
                if(ImageConversion.LoadImage(tex,bytes,true)) return tex;
                Destroy(tex);
                return null;
            }
        }
        static RawImage Picture(Transform p,Texture2D source) {
            var image=Controls.Rect(p,"Picture",17,91,620,186).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.texture=source;
            return image;
        }
        internal void Build(RectTransform box) {
            latest=Load("LiquidLatest");
            classic=Load("LiquidClassic");
            Controls.Box(box,"Border",15,89,624,190,Controls.Black);
            // The left crop reveals the earlier version over the full current image.
            scene=Picture(box,latest).rectTransform;
            scene.GetComponent<RawImage>().raycastTarget=true;
            var front=Picture(box,classic);
            var line=Controls.Box(box,"Divider",0,91,2,186,Controls.White).rectTransform;
            Image fill;
            slider=Controls.Track(box,5,317,644,out fill);
            fill.color=Controls.Edge;
            slider.onValueChanged.AddListener(delegate(float fraction) {
                front.rectTransform.sizeDelta=new Vector2(620*fraction,186);
                front.uvRect=new Rect(0,0,fraction,1);
                line.anchoredPosition=new Vector2(16+620*fraction,-91);
            });
            slider.value=.5f;
        }
        void OnDestroy() {
            if(latest!=null) Destroy(latest);
            if(classic!=null) Destroy(classic);
        }
    }
}
