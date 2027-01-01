using UnityEngine;

namespace OxygenOptional {
    // Hexalent has idle and UI frames but no placement drawing. Sketch a
    // honeycomb with faceted ribs and two budding pods, once per colony.
    internal static class HexalentPlan {
        const int Width=160, Height=224;
        static Sprite lines;
        static Texture2D sheet;
        static bool unavailable;
        internal static void Clear(){
            if(lines!=null) Object.Destroy(lines);
            if(sheet!=null) Object.Destroy(sheet);
            lines=null; sheet=null; unavailable=false;
        }
        internal static bool Draw(KBatchedAnimController anim){
            if(unavailable) return false;
            GameObject sketch=null;
            try {
                if(anim==null || anim.curBuild==null || anim.curBuild.symbols==null || anim.curBuild.GetSymbol("plant")==null) return false;
                if(lines==null) Create();
                sketch=new GameObject("OO-HexalentPlan");
                sketch.layer=anim.gameObject.layer;
                sketch.transform.SetParent(anim.transform,false);
                var pen=sketch.AddComponent<SpriteRenderer>();
                pen.sprite=lines;
                if(pen.sharedMaterial==null || pen.sharedMaterial.shader==null || !pen.sharedMaterial.shader.isSupported)
                    throw new System.NotSupportedException("Sprite shader");
                pen.color=anim.TintColour;
                // The owner and the drawing are destroyed together. Only
                // react when BuildTool changes the validity tint.
                anim.OnTintChanged+=delegate(Color tint){if(pen!=null) pen.color=tint;};
                anim.SetSymbolVisiblity("plant",false);
                return true;
            } catch(System.Exception e){
                if(sketch!=null) Object.Destroy(sketch);
                unavailable=true;
                Debug.LogWarning("[OxygenOptional] Using native Hexalent preview. "+e.Message);
                return false;
            }
        }
        static void Create(){
            var art=new Color32[Width*Height];
            // Coordinates are in the drawing's local space, measured up from the soil.
            Stroke(art,2.4f, 36,10, 31,39, 36,74);
            Stroke(art,2.4f, 33,111, 44,147, 48,176, 68,210, 99,205, 114,178, 116,160);
            Stroke(art,2.4f, 123,118, 129,97, 122,66, 126,37, 117,10, 73,7, 36,10);
            Stroke(art,2, 36,74, 63,78, 81,49, 66,9);
            Stroke(art,2, 81,49, 108,51, 122,66);
            Stroke(art,2, 108,51, 114,26, 110,11);
            Stroke(art,2, 63,78, 75,113, 106,111, 122,66);
            Stroke(art,2, 75,113, 61,141, 44,147);
            Stroke(art,2, 61,141, 77,177, 114,178);
            Stroke(art,2, 77,177, 68,210);
            Stroke(art,1.25f, 46,20, 42,37, 45,54);
            Stroke(art,1.25f, 73,78, 82,101, 99,101);
            Stroke(art,1.25f, 53,155, 56,174, 63,185);
            Stroke(art,1.25f, 96,21, 101,37, 96,38);
            Stroke(art,1.25f, 87,184, 101,185);
            // Opposed pods, socket rings and glints.
            Stroke(art,2, 106,111, 96,122, 94,135, 99,148, 126,166, 137,166, 146,159, 151,144, 150,131, 142,121, 132,118, 111,117);
            Stroke(art,1.65f, 126,166, 119,157, 118,146, 122,130, 132,118);
            Stroke(art,1.3f, 128,156, 135,156, 140,150);
            Stroke(art,2.2f, 36,74, 17,78, 10,89, 11,101, 16,111, 24,115, 52,104, 57,95, 54,84, 46,76);
            Stroke(art,1.5f, 24,115, 31,110, 35,98, 32,86, 24,76);
            Stroke(art,1.2f, 18,97, 20,104, 24,105);
            Stroke(art,1.6f, 86,135, 82,140, 85,146, 89,143, 86,135);
            Stroke(art,1.4f, 53,27, 50,32, 54,35, 57,31, 53,27);
            sheet=new Texture2D(Width,Height,TextureFormat.RGBA32,true);
            sheet.wrapMode=TextureWrapMode.Clamp;
            sheet.SetPixels32(art);
            sheet.Apply(true,true);
            // The low edge between the two feet is at (73,7). Keep that
            // stroke on the soil line on both the cursor and the order.
            lines=Sprite.Create(sheet,new Rect(0,0,Width,Height),new Vector2(.5f,7f/Height),110f,0,SpriteMeshType.FullRect);
        }
        static void Stroke(Color32[] pixels,float radius,params int[] points){
            for(int i=2;i<points.Length;i+=2){
                int x0=points[i-2], y0=points[i-1], x1=points[i],y1=points[i+1];
                var start=new Vector2(x0,y0);
                var v=new Vector2(x1-x0,y1-y0);
                float inv=1f/v.sqrMagnitude;
                int right=Mathf.Min(Width-1,Mathf.Max(x0,x1)+4), top=Mathf.Min(Height-1,Mathf.Max(y0,y1)+4);
                for(int y=Mathf.Max(0,Mathf.Min(y0,y1)-4);y<=top;y++)
                    for(int x=Mathf.Max(0,Mathf.Min(x0,x1)-4);x<=right;x++){
                        var p=new Vector2(x,y)-start;
                        float d=(p-v*Mathf.Clamp01(Vector2.Dot(p,v)*inv)).magnitude;
                        int n=y*Width+x;
                        byte a=(byte)(215*Mathf.Clamp01(radius+.5f-d));
                        if(a>pixels[n].a) pixels[n]=new Color32(255,255,255,a);
                    }
            }
        }
    }
}
