using UnityEngine;

namespace OxygenOptional {
    // Only the arrow is custom. Item icons come from the game's UI sprites.
    internal static class MenuArtwork {
        static Sprite arrow;
        static readonly Color32 ink=new Color32(18,14,19,255);
        internal static Sprite CameraReturn { get { return arrow!=null?arrow:arrow=CreateArrow(); } }

        static Sprite CreateArrow() {
            const string name="OO camera return";
            const int n=128;
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,true);
            texture.name=name;
            texture.hideFlags=HideFlags.HideAndDontSave;
            texture.filterMode=FilterMode.Trilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            var colors=new Color32[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                colors[y*n+x]=ReturnPixel((x+.5f)*32/n,32-(y+.5f)*32/n);
            texture.SetPixels32(colors);
            texture.Apply(true,true);
            var sprite=Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            sprite.name=name;
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }

        static Color32 ReturnPixel(float x,float y) {
            // A hairpin stroke with a rounded tail and a left-pointing head.
            float dx=x-18,dy=y-17.5f;
            float arc=dx>=0?Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-7.5f):
                Mathf.Sqrt(Mathf.Pow(Mathf.Min(0,x-13),2)+Mathf.Pow(Mathf.Abs(dy)-7.5f,2));
            float head=Mathf.Max(x-14,(Mathf.Abs(y-10)-.68f*(x-3))*.83f);
            float edge=Mathf.Min(head,arc-2.9f);
            if(edge>2) return default(Color32);
            if(edge>0) return ink;
            return y>22?new Color32(54,207,87,255):new Color32(107,255,121,255);
        }
    }
}
