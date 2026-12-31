using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal sealed class GasHatching {
        readonly GasCoverage coverage=new GasCoverage();
        readonly List<GasHatchGraphic> batches=new List<GasHatchGraphic>();
        RectTransform root;
        int world=-1,left,right,bottom,top;
        float nextCheck;
        int density;
        Texture2D hatch;
        internal void Hide() {
            if(world==-1) return;
            world=-1;
            if(root!=null) root.gameObject.SetActive(false);
        }
        internal void Dispose() {
            if(root!=null) UnityEngine.Object.Destroy(root.gameObject);
            if(hatch!=null) UnityEngine.Object.Destroy(hatch);
        }

        // PressureMonitor tests strictly greater than four kilograms of *gas*.
        // Visibility matches OverlayModes.Mode.AnyCellsVisible in the stock UI.
        bool Scan(int id,int width,int height) {
            var area=GridVisibleArea.GetVisibleArea();
            int l=Math.Max(0,area.Min.x),r=Math.Min(width,area.Max.x+1);
            int b=Math.Max(0,area.Min.y),t=Math.Min(height,area.Max.y+1);
            if(l>=r || b>=t) { Hide(); return false; }
            bool moved=id!=world || l<=left && left>0 || r>=right && right<width ||
                b<=bottom && bottom>0 || t>=top && top<height ||
                right-left>r-l+16 || top-bottom>t-b+16;
            if(!moved && Time.unscaledTime<nextCheck) return false;
            nextCheck=Time.unscaledTime+.125f;
            if(moved) {
                world=id;
                left=Math.Max(0,l-4); right=Math.Min(width,r+4);
                bottom=Math.Max(0,b-4); top=Math.Min(height,t+4);
                coverage.SetArea(left,bottom,right-left,top-bottom);
            }
            bool changed=moved;
            var cells=coverage.cells;
            for(int y=bottom;y<top;y++) {
                int i=(y-bottom)*(right-left);
                for(int cell=y*width+left,end=y*width+right;cell<end;cell++,i++) {
                    bool high=Grid.Visible[cell]>20 && Grid.WorldIdx[cell]==id &&
                        Grid.Mass[cell]>4f && Grid.Element[cell].IsGas;
                    if(high==cells[i]) continue;
                    cells[i]=high;
                    changed=true;
                }
            }
            if(changed) coverage.Collect();
            return changed;
        }
        internal void Update() {
            var camera=Game.MainCamera;
            if(camera==null || ClusterManager.Instance==null || GameScreenManager.Instance==null ||
                Grid.WidthInCells<=0 || Grid.HeightInCells<=0) { Hide(); return; }
            var canvas=GameScreenManager.Instance.ssOverlayCanvas.transform as RectTransform;
            Vector2 origin;
            if(canvas==null || !ColonyOverlayView.Project(camera,canvas,Vector3.zero,out origin)) { Hide(); return; }
            bool changed=Scan(ClusterManager.Instance.activeWorldId,Grid.WidthInCells,Grid.HeightInCells);
            if(world<0) return;
            if(coverage.spans.Count==0) {
                if(root!=null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            if(root==null) {
                batches.Clear();
                root=Controls.Rect(canvas,"OO-HighGas",0,0,Grid.WidthInCells,Grid.HeightInCells);
                root.pivot=Vector2.zero;
                root.SetAsFirstSibling();
                changed=true;
            }
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            // Follow every camera movement while reusing the same geometry.
            root.localPosition=origin;
            float zoom=canvas.rect.height/(2f*camera.orthographicSize);
            if(zoom<=0) return;
            root.localScale=new Vector3(zoom,zoom,1);
            // Whole periods per cell prevent the pattern sliding as we zoom.
            int repeats=zoom>96?4:zoom>48?2:1;
            if(!changed && density==repeats) return;
            density=repeats;
            if(hatch==null) hatch=MakeHatch();
            int n=0;
            for(int i=0;i<coverage.spans.Count;i+=GasHatchGraphic.Limit,n++) {
                if(n==batches.Count) {
                    var rt=Controls.Rect(root,"Pressure",0,0,Grid.WidthInCells,Grid.HeightInCells);
                    rt.pivot=rt.anchorMin=rt.anchorMax=Vector2.zero;
                    rt.anchoredPosition=Vector2.zero;
                    batches.Add(rt.gameObject.AddComponent<GasHatchGraphic>());
                }
                batches[n].Show(coverage.spans,i,hatch,repeats);
            }
            for(;n<batches.Count;n++) batches[n].gameObject.SetActive(false);
        }

        // A narrow amber stripe with a soft shadow stays visible over both
        // cyan and red breathing bands. Keep the rest of each period clear.
        static Texture2D MakeHatch() {
            var pixels=new Color32[64];
            for(int i=0;i<pixels.Length;i++) {
                float d=Mathf.Abs(i-31.5f);
                float stripe=Mathf.Clamp01((5.5f-d)/2.5f);
                float shadow=Mathf.Clamp01((8.5f-d)/3f);
                pixels[i]=Color.Lerp(new Color(.19f,.11f,.09f,.21f*shadow),
                    new Color(1f,.82f,.37f,.48f),stripe);
            }
            var texture=new Texture2D(pixels.Length,1,TextureFormat.RGBA32,true);
            texture.name="OO-PressureHatch";
            texture.wrapMode=TextureWrapMode.Repeat;
            texture.filterMode=FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }
    }

    // Stay below Unity UI's 65,000 vertex ceiling even in a checkerboard.
    internal sealed class GasHatchGraphic : Graphic {
        internal const int Limit=15000;
        List<GasCoverage.Span> spans;
        Texture hatch;
        int start,density;
        public override Texture mainTexture { get { return hatch!=null?hatch:base.mainTexture; } }
        internal void Show(List<GasCoverage.Span> runs,int offset,Texture texture,int repeats) {
            raycastTarget=false;
            spans=runs; start=offset; density=repeats;
            if(hatch!=texture) { hatch=texture; SetMaterialDirty(); }
            if(!gameObject.activeSelf) gameObject.SetActive(true);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            if(spans==null) return;
            int end=Math.Min(start+Limit,spans.Count);
            for(int i=start;i<end;i++) {
                var s=spans[i];
                int v=mesh.currentVertCount;
                float u=(s.right-s.x)*density;
                mesh.AddVert(new Vector3(s.x,s.y),color,new Vector2(0,.5f));
                mesh.AddVert(new Vector3(s.x,s.y+1),color,new Vector2(-density,.5f));
                mesh.AddVert(new Vector3(s.right,s.y+1),color,new Vector2(u-density,.5f));
                mesh.AddVert(new Vector3(s.right,s.y),color,new Vector2(u,.5f));
                mesh.AddTriangle(v,v+1,v+2);
                mesh.AddTriangle(v,v+2,v+3);
            }
        }
    }
}
