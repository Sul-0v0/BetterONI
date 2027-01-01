using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Monochrome, tintable menu art. The UI thread builds one shared sheet on
    // first use. The atlas and sprites are reused across tabs and window opens.
    internal static class MenuGlyphs {
        const int Columns=6, Cell=64, Size=48, Pad=(Cell-Size)/2;
        const string Arrow="Chevron";
        static readonly string[] names={
            "通用","画面","生产","耕牧","复制人","概览",
            "航天","电力","温控","储存","制氧","气液输送",
            "固体运输","信号","种植","间歇泉","全部","筛选","设置","示意","RestoreStock","PageArrow",Arrow
        };
        static Sprite[] sprites;

        internal static void Chevron(Transform pivot) {
            Place(pivot,names.Length-1,-9,-7,18,14);
        }

        internal static void PageArrow(Transform button,bool back) {
            var arrow=Icon(button,"PageArrow",0,0,18).rectTransform;
            arrow.anchorMin=arrow.anchorMax=arrow.pivot=Vector2.one*.5f;
            if(back) arrow.localScale=new Vector3(-1,1,1);
        }

        internal static Image Icon(Transform parent,string name,float x,float y,float size) {
            int index=System.Array.IndexOf(names,name=="畜牧"?"耕牧":name);
            return Place(parent,index<0?0:index,x,y,size,size);
        }

        static Image Place(Transform parent,int index,float x,float y,float w,float h) {
            if(sprites==null || sprites[index]==null) sprites=Build();
            var image=Controls.Paint(Controls.Rect(parent,names[index],x,y,w,h),Controls.Label);
            image.sprite=sprites[index];
            image.raycastTarget=false;
            return image;
        }

        static Rect Region(int i) {
            return new Rect(i%Columns*Cell+Pad,i/Columns*Cell+Pad,Size,Size);
        }

        static Sprite[] Build() {
            // The transparent gutters isolate neighboring glyphs at small UI
            // scales. Keep white RGB even where alpha is zero for clean edges.
            int width=Columns*Cell,height=(names.Length+Columns-1)/Columns*Cell;
            var pixels=new Color32[width*height];
            var clear=new Color32(255,255,255,0);
            for(int i=0;i<pixels.Length;i++) pixels[i]=clear;
            var mask=new Mask();
            for(int i=0;i<names.Length;i++) {
                Rect r=Region(i);
                mask.Draw(names[i]);
                for(int y=0;y<Size;y++) for(int x=0;x<Size;x++)
                    pixels[((int)r.y+Size-1-y)*width+(int)r.x+x].a=mask.Alpha[y*Size+x];
            }
            var atlas=new Texture2D(width,height,TextureFormat.RGBA32,true);
            atlas.name="OO menu glyphs";
            atlas.wrapMode=TextureWrapMode.Clamp;
            atlas.filterMode=FilterMode.Trilinear;
            atlas.hideFlags=HideFlags.HideAndDontSave;
            atlas.SetPixels32(pixels);
            atlas.Apply(true,true);
            var result=new Sprite[names.Length];
            for(int i=0;i<result.Length;i++) {
                var sprite=Sprite.Create(atlas,Region(i),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                sprite.name=names[i];
                sprite.hideFlags=HideFlags.HideAndDontSave;
                result[i]=sprite;
            }
            return result;
        }

        // Source coordinates are 24 x 24, measured from the upper left.
        // One point is a disk, two a capsule, three or more a closed shape.
        // Expanding its silhouette by radius rounds all outside corners.
        sealed class Mask {
            internal readonly byte[] Alpha=new byte[Size*Size];
            void Fill(float radius,params float[] path) { Stamp(false,radius,path); }
            void Cut(float radius,params float[] path) { Stamp(true,radius,path); }
            void Stamp(bool cut,float radius,float[] p) {
                float left=p[0],right=left,top=p[1],bottom=top;
                for(int i=2;i<p.Length;i+=2) {
                    left=Mathf.Min(left,p[i]); right=Mathf.Max(right,p[i]);
                    top=Mathf.Min(top,p[i+1]); bottom=Mathf.Max(bottom,p[i+1]);
                }
                const int scale=Size/24;
                int x0=Mathf.Max(0,Mathf.FloorToInt((left-radius)*scale));
                int y0=Mathf.Max(0,Mathf.FloorToInt((top-radius)*scale));
                int x1=Mathf.Min(Size,Mathf.CeilToInt((right+radius)*scale));
                int y1=Mathf.Min(Size,Mathf.CeilToInt((bottom+radius)*scale));
                for(int row=y0;row<y1;row++) for(int col=x0;col<x1;col++) {
                    float x=(col+.5f)/scale,y=(row+.5f)/scale;
                    float nearest=float.MaxValue;
                    bool inside=false;
                    for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2) {
                        float dx=p[i]-p[j],dy=p[i+1]-p[j+1];
                        float u=x-p[j],v=y-p[j+1],length=dx*dx+dy*dy;
                        if((p[j+1]>y)!=(p[i+1]>y) && u<v*dx/dy) inside=!inside;
                        float t=length>0?Mathf.Clamp01((u*dx+v*dy)/length):0;
                        u-=dx*t; v-=dy*t;
                        nearest=Mathf.Min(nearest,u*u+v*v);
                    }
                    float edge=radius+(inside?1:-1)*Mathf.Sqrt(nearest);
                    int a=Mathf.RoundToInt(255*Mathf.Clamp01(.5f+edge*scale));
                    int index=row*Size+col;
                    Alpha[index]=(byte)(cut?Mathf.Min(Alpha[index],255-a):Mathf.Max(Alpha[index],a));
                }
            }

            internal void Draw(string name) {
                System.Array.Clear(Alpha,0,Alpha.Length);
                switch(name) {
                    case "PageArrow":
                        Fill(2,8,4,16,12);
                        Fill(2,16,12,8,20);
                        break;
                    case Arrow:
                        // One continuous rounded silhouette, centered on the fold pivot.
                        Fill(2,3,5,12,14,21,5,21,10,12,19,3,10);
                        break;
                    case "RestoreStock":
                        // A counterclockwise turn with a rounded tail and open arrowhead.
                        Fill(9.7f,12.5f,12); Cut(6.7f,12.5f,12);
                        Cut(0,0,11,12.5f,11,12.5f,12,0,22.5f);
                        Fill(1.5f,6.2f,17.3f);
                        Fill(1.5f,3,4.5f,3,11); Fill(1.5f,3,11,9.5f,11);
                        break;
                    case "通用":
                        for(int y=5;y<=19;y+=7) {
                            Fill(1.2f,3,y,21,y);
                            Fill(1.9f,y==12?16:8,y-1.2f,y==12?16:8,y+1.2f);
                        }
                        break;
                    case "画面":
                        Fill(1.5f,3,4,21,4,21,16,3,16);
                        Cut(.5f,4.5f,5.5f,19.5f,5.5f,19.5f,14.5f,4.5f,14.5f);
                        Fill(.5f,6,13,9,10,11,12,15,8,18,13);
                        Fill(1.5f,12,17,12,20); Fill(1.25f,7,21,17,21);
                        break;
                    case "生产":
                        Fill(.8f,3,21,3,9,9,13,9,9,15,13,16,3,20,3,21,21);
                        for(int x=7;x<=17;x+=5) Cut(1.15f,x,17,x,18);
                        break;
                    case "耕牧":
                        Fill(2.2f,4,10); Fill(2.5f,9,5.5f); Fill(2.5f,15,5.5f); Fill(2.2f,20,10);
                        Fill(3.4f,7.5f,17.5f,11,14,13,14,16.5f,17.5f,12,17);
                        break;
                    case "复制人":
                        Fill(5.8f,12,8);
                        Cut(1.1f,9.6f,8); Cut(1.1f,14.4f,8);
                        Fill(1.3f,4,20,6,17,9,16,15,16,18,17,20,20);
                        break;
                    case "概览":
                        Fill(1,2,12,6,8,10,6,14,6,18,8,22,12,18,16,14,18,10,18,6,16);
                        Cut(5,12,12); Fill(2.7f,12,12);
                        break;
                    case "航天":
                        Fill(.7f,6,13,10,7,15,4,21,3,20,9,17,14,11,18);
                        Fill(.7f,3,11,6,7,11,7,8,11);
                        Fill(.7f,13,21,17,18,17,13,13,16);
                        Cut(2.3f,15,9);
                        Fill(1.25f,3,21,7,17);
                        break;
                    case "电力":
                        Fill(.85f,14,2,4,14,11,14,9,22,20,9,13,9);
                        break;
                    case "温控":
                        Fill(3.9f,14,5.5f,14,16); Fill(5.8f,14,16.8f);
                        Cut(1.6f,14,5.5f,14,16); Cut(3.5f,14,16.8f);
                        Fill(1,14,10,14,17); Fill(1.9f,14,17);
                        Fill(1,4,5,7,5); Fill(1,5,9,7,9);
                        break;
                    case "储存":
                        Fill(1.25f,3,4,21,4,21,6,3,6);
                        Fill(1,4.5f,10,19.5f,10,19.5f,20,4.5f,20);
                        Cut(1.2f,9.5f,13,14.5f,13);
                        break;
                    case "制氧":
                        Fill(6.2f,7.5f,15.5f); Cut(3.7f,7.5f,15.5f);
                        Fill(4.8f,16.5f,6.5f); Cut(2.5f,16.5f,6.5f);
                        Fill(2.8f,19,17);
                        break;
                    case "气液输送":
                        Fill(3,5,7,12,7); Fill(3,12,7,12,17); Fill(3,12,17,19,17);
                        Fill(1.7f,3,3,3,11); Fill(1.7f,21,13,21,21);
                        break;
                    case "固体运输":
                        Fill(4,5.5f,17.5f,18.5f,17.5f);
                        for(int x=6;x<=18;x+=6) Cut(1.7f,x,17.5f);
                        Fill(1,6,4,14,4,14,11,6,11); Cut(.9f,10,3,10,6);
                        break;
                    case "信号":
                        // A square pulse with input and output nodes.
                        Fill(1.5f,3,17,7,17); Fill(1.5f,7,17,7,6);
                        Fill(1.5f,7,6,17,6); Fill(1.5f,17,6,17,17);
                        Fill(1.5f,17,17,21,17); Fill(2.3f,3,17); Fill(2.3f,21,17);
                        break;
                    case "间歇泉":
                        Fill(1.3f,3,20,8,15,16,15,21,20,3,20);
                        Fill(1.2f,12,12,12,4); Fill(1.2f,8,11,5,8);
                        Fill(1.2f,16,11,19,8); Fill(1.4f,5,4); Fill(1.4f,19,4);
                        break;
                    case "种植":
                        Fill(1,12,12,13,7,16,4,21,3,20,8,17,11);
                        Fill(1,12,17,11,12,8,9,3,8,4,13,7,16);
                        Fill(1.2f,12,11,12,21); Fill(1.2f,6,21,18,21);
                        break;
                    case "全部":
                        for(int x=6;x<=18;x+=12) for(int y=6;y<=18;y+=12)
                            Fill(1.4f,x-2.7f,y-2.7f,x+2.7f,y-2.7f,x+2.7f,y+2.7f,x-2.7f,y+2.7f);
                        break;
                    case "筛选":
                        Fill(.9f,3,4,21,4,21,6,14,14,14,19,10,21,10,14,3,6);
                        break;
                    case "设置":
                        Fill(8,12,12);
                        Fill(2.1f,3,12,21,12); Fill(2.1f,12,3,12,21);
                        Fill(2.1f,5.6f,5.6f,18.4f,18.4f); Fill(2.1f,5.6f,18.4f,18.4f,5.6f);
                        Cut(3.9f,12,12);
                        break;
                    case "示意":
                        Fill(2.8f,4,5,20,5,20,19,4,19);
                        Cut(.7f,4,5,20,5,20,19,4,19);
                        Fill(1.9f,8,9);
                        Fill(1,3,18,8,13.5f); Fill(1,8,13.5f,11,16.5f);
                        Fill(1,11,16.5f,17,10.5f); Fill(1,17,10.5f,21,14.5f);
                        break;
                }
            }
        }
    }
}
