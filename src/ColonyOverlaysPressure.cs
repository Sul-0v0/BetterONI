using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal sealed class GasRange {
        readonly GasCoverage coverage=new GasCoverage();
        readonly List<GasRangeGraphic> batches=new List<GasRangeGraphic>();
        RectTransform root;
        int world=-1,left,right,bottom,top,revision;
        float nextCheck;
        Vector2 lastOrigin;
        float lastZoom;
        readonly Texture2D[] tiles=new Texture2D[GasCoverage.MaskCount];
        internal void Hide() {
            if(world==-1) return;
            world=-1;
            if(root!=null) root.gameObject.SetActive(false);
        }
        internal void Dispose() {
            if(root!=null) UnityEngine.Object.Destroy(root.gameObject);
            foreach(var tile in tiles) if(tile!=null) UnityEngine.Object.Destroy(tile);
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
            // Never wait for a timer after a simulation step. The fallback
            // also covers visibility changes and edits while paused.
            if(!moved && revision==ColonyOverlays.GridRevision && Time.unscaledTime<nextCheck) return false;
            revision=ColonyOverlays.GridRevision;
            nextCheck=Time.unscaledTime+.25f;
            if(moved) {
                world=id;
                left=Math.Max(0,l-4); right=Math.Min(width,r+4);
                bottom=Math.Max(0,b-4); top=Math.Min(height,t+4);
                coverage.SetArea(left,bottom,right-left,top-bottom);
            }
            bool changed=moved;
            var cells=coverage.cells;
            var visible=Grid.Visible;
            var worlds=Grid.WorldIdx;
            var elements=Grid.Element;
            for(int y=bottom;y<top;y++) {
                int i=(y-bottom)*(right-left);
                for(int cell=y*width+left,end=y*width+right;cell<end;cell++,i++) {
                    bool high=visible[cell]>20 && worlds[cell]==id &&
                        Grid.Mass[cell]>4f && elements[cell].IsGas;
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
            bool changed=Scan(ClusterManager.Instance.activeWorldId,Grid.WidthInCells,Grid.HeightInCells);
            if(world<0) return;
            if(coverage.Empty) {
                if(changed && root!=null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            var target=GameScreenManager.Instance.ssOverlayCanvas;
            var canvas=target==null?null:target.transform as RectTransform;
            Vector2 origin;
            if(canvas==null || !ColonyOverlayView.Project(camera,canvas,Vector3.zero,out origin)) { Hide(); return; }
            float zoom=canvas.rect.height/(2f*camera.orthographicSize);
            if(!(zoom>0f) || float.IsInfinity(zoom)) { Hide(); return; }
            if(root==null) {
                batches.Clear();
                root=Controls.Rect(canvas,"OO-HighGas",0,0,Grid.WidthInCells,Grid.HeightInCells);
                root.anchorMin=root.anchorMax=Vector2.one*.5f;
                root.pivot=Vector2.zero;
                root.SetAsFirstSibling();
                lastZoom=0;
                changed=true;
            }
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            // Pan and scale independently. Avoid writing Unity transforms on
            // stationary frames, even when the gas itself changes.
            if(lastZoom==0 || !origin.Equals(lastOrigin)) {
                root.localPosition=origin;
                lastOrigin=origin;
            }
            if(zoom!=lastZoom) {
                root.localScale=new Vector3(zoom,zoom,1);
                lastZoom=zoom;
            }
            if(!changed) return;
            int n=0;
            for(int mask=0;mask<tiles.Length;mask++) {
                var runs=coverage.spans[mask];
                if(runs.Count==0) continue;
                if(tiles[mask]==null) tiles[mask]=MakeTile(mask);
                for(int i=0;i<runs.Count;i+=GasRangeGraphic.Limit,n++) {
                    if(n==batches.Count) {
                        var rt=Controls.Rect(root,"Pressure",0,0,Grid.WidthInCells,Grid.HeightInCells);
                        rt.pivot=rt.anchorMin=rt.anchorMax=Vector2.zero;
                        rt.anchoredPosition=Vector2.zero;
                        batches.Add(rt.gameObject.AddComponent<GasRangeGraphic>());
                    }
                    batches[n].Show(runs,i,tiles[mask],mask);
                }
            }
            for(;n<batches.Count;n++) batches[n].gameObject.SetActive(false);
        }

        internal static readonly Color DashColor=new Color(144f/255f,1f,80f/255f,1f);
        static readonly Color RimColor=new Color(.04f,.19f,.11f,1f);

        // Two dashes per tile. Take the nearest exposed edge so corners share one rim.
        static float DashDistance(float inward,float along) {
            return Math.Max(inward,Math.Min(along,.5f-along)-.0625f);
        }
        static Texture2D MakeTile(int mask) {
            const int size=64;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
                float u=(x+.5f)/size, v=(y+.5f)/size;
                float dx=Math.Min(u,1-u), dy=Math.Min(v,1-v);
                float vertical=(mask & (u<.5f?GasCoverage.Left:GasCoverage.Right))!=0?DashDistance(dx,dy):1;
                float horizontal=(mask & (v<.5f?GasCoverage.Bottom:GasCoverage.Top))!=0?DashDistance(dy,dx):1;
                // Bake the dark inner rim into the same tile. It separates the green
                // from breathable cyan without changing the oxygen overlay underneath.
                float d=Math.Min(vertical,horizontal)*size;
                float line=Mathf.Clamp01(4.5f-d);
                float rim=Mathf.Clamp01((7f-d)*.5f)*(1f-line);
                float dot=.5f*Mathf.Clamp01((.064f-(float)Math.Sqrt(dx*dx+dy*dy))*60f);
                var tint=Color.Lerp(DashColor,RimColor,rim);
                float a=Math.Max(dot,Math.Max(line,.72f*rim));
                pixels[y*size+x]=new Color(tint.r,tint.g,tint.b,.05f+.95f*a);
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.name="OO-PressureRange-"+mask;
            // A span can repeat only along an axis without exposed ends.
            // Mirror prevents the opposite edge bleeding in at other scales.
            texture.wrapMode=TextureWrapMode.Mirror;
            texture.filterMode=FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }
    }

    // Stay below Unity UI's 65,000 vertex ceiling even in a checkerboard.
    internal sealed class GasRangeGraphic : Graphic {
        internal const int Limit=15000;
        List<GasCoverage.Span> spans;
        Texture tile;
        int start,mask=-1;
        public override Texture mainTexture { get { return tile!=null?tile:base.mainTexture; } }
        internal void Show(List<GasCoverage.Span> runs,int offset,Texture texture,int edges) {
            raycastTarget=false;
            spans=runs; start=offset;
            if(mask!=edges || tile!=texture) { mask=edges; tile=texture; SetMaterialDirty(); }
            if(!gameObject.activeSelf) gameObject.SetActive(true);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            if(spans==null) return;
            int end=Math.Min(start+Limit,spans.Count);
            Color32 tint=color;
            for(int i=start;i<end;i++) {
                var s=spans[i];
                int v=mesh.currentVertCount;
                float w=s.right-s.x,h=s.top-s.y;
                mesh.AddVert(new Vector3(s.x,s.y),tint,Vector2.zero);
                mesh.AddVert(new Vector3(s.x,s.top),tint,new Vector2(0,h));
                mesh.AddVert(new Vector3(s.right,s.top),tint,new Vector2(w,h));
                mesh.AddVert(new Vector3(s.right,s.y),tint,new Vector2(w,0));
                mesh.AddTriangle(v,v+1,v+2);
                mesh.AddTriangle(v,v+2,v+3);
            }
        }
    }
}
