using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // One owner per screenshot. Zoom reuses its texture. No capture, file IO,
    // or image decoding while playing or simply browsing the settings list.
    internal sealed class GuidePhoto : MonoBehaviour {
        Texture2D picture;

        internal Texture2D Terrain(bool wall) {
            try {picture=NaturalTerrainArt.Load(wall);}
            catch(System.Exception e) {Debug.LogWarning("[OxygenOptional] Terrain example: "+e.Message);}
            return picture;
        }

        internal Texture2D Load(string key) {
            var assembly=typeof(GuidePhoto).Assembly;
            string name="Guide"+key;
            using(var stream=assembly.GetManifestResourceStream("OxygenOptional."+name+".png") ??
                             assembly.GetManifestResourceStream("OxygenOptional."+name+".jpg")) {
                if(stream==null) return null;
                var bytes=new System.IO.BinaryReader(stream).ReadBytes((int)stream.Length);
                picture=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!ImageConversion.LoadImage(picture,bytes,true)) return null;
                picture.name=name;
                picture.wrapMode=TextureWrapMode.Clamp;
                return picture;
            }
        }
        void OnDestroy() {
            if(picture!=null) Destroy(picture);
        }
    }

    internal sealed partial class QualityGuide {
        GameObject enlarged;
        bool pictureHint;

        internal void Back() {
            if(enlarged==null) { Close(); return; }
            enlarged.SetActive(false);
            Object.Destroy(enlarged);
            enlarged=null;
        }
        static RawImage Fit(Transform parent,Texture texture,int x,int y,int w,int h,Rect? region=null) {
            Rect uv=region??new Rect(0,0,1,1);
            float sw=texture.width*uv.width,sh=texture.height*uv.height;
            float scale=Mathf.Min(w/sw,h/sh);
            int width=Mathf.RoundToInt(sw*scale),height=Mathf.RoundToInt(sh*scale);
            var rect=Controls.Rect(parent,"Screenshot",x+(w-width)/2,y+(h-height)/2,width,height);
            var image=rect.gameObject.AddComponent<RawImage>();
            image.texture=texture;
            image.uvRect=uv;
            image.raycastTarget=false;
            return image;
        }
        void Zoom(Texture texture,Rect? region) {
            if(enlarged!=null || texture==null) return;
            var dim=Controls.Box(overlay,"Enlarged",0,0,0,0,new Color(.035f,.043f,.066f,.97f));
            enlarged=dim.gameObject;
            Controls.Stretch(dim.rectTransform);
            dim.raycastTarget=true;
            var button=enlarged.AddComponent<Button>();
            button.transition=Selectable.Transition.None;
            button.onClick.AddListener(Back);
            Fit(dim.transform,texture,13,14,896,699,region);
            Caption(dim.transform,"点击图片或按 Esc 返回",12,717,898,42,16,Controls.Light,false,TextAlignmentOptions.Center);
        }
        GameObject Photo(Transform root,string key,int x,int y,int w,int h) {
            var box=Controls.Rect(root,"Photo"+key,x,y,w,h);
            Rect? region=null;
            if(MenuText.English && Illustrated(box,key,w,h,out region))return box.gameObject;
            var texture=box.gameObject.AddComponent<GuidePhoto>().Load(key);
            if(texture==null) return box.gameObject;
            var image=Fit(box,texture,0,0,w,h,region);
            if(!pictureHint) {
                Caption(root,"点击图片放大",433,3,158,46,14,Controls.Title,false,TextAlignmentOptions.Right);
                pictureHint=true;
            }
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();
            button.transition=Selectable.Transition.None;
            NativeUI.Click(button);
            button.onClick.AddListener(delegate { Zoom(texture,region); });
            return box.gameObject;
        }
    }
}
