using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Only the two temporary prefabs get this component. The finished terrain
    // and its actual construction material stay under the game's control.
    internal static partial class NaturalTerrainArt {
        internal static void Setup(GameObject go,bool wall,bool preview) {
            var marker=go.AddOrGet<TerrainArtMarker>();
            marker.wall=wall; marker.preview=preview;
        }
        internal static Texture2D Load(bool wall) {
            string name=wall?"Granite":"Sandstone";
            byte[] data;
            using(var stream=typeof(NaturalTerrainArt).Assembly.GetManifestResourceStream("OxygenOptional.Terrain."+name+".png")) {
                if(stream==null)throw new InvalidOperationException("Missing terrain art: "+name);
                data=new byte[stream.Length];
                for(int n=0;n<data.Length;) {
                    int read=stream.Read(data,n,data.Length-n);
                    if(read==0)throw new InvalidOperationException("Incomplete terrain art");
                    n+=read;
                }
            }
            var result=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try {
                if(!ImageConversion.LoadImage(result,data,true) ||
                   result.width!=TerrainArtCells.Pitch*TerrainArtCells.Slots || result.height!=result.width)
                    throw new InvalidOperationException("Unexpected terrain art: "+name);
                result.name="OO-"+name;
                result.filterMode=FilterMode.Bilinear;
                result.wrapMode=TextureWrapMode.Clamp;
                return result;
            } catch {UnityEngine.Object.Destroy(result);throw;}
        }
    }

    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class TerrainArtMarker : KMonoBehaviour {
        public bool wall,preview;
        TerrainArtView owner;
        internal KBatchedAnimController animator;
        internal int cell;
        protected override void OnSpawn() {
            base.OnSpawn();
            Attach();
        }
        protected override void OnCmpEnable() {
            base.OnCmpEnable();
            if(isSpawned)Attach();
        }
        void Attach() {
            if(owner!=null || Game.Instance==null || Grid.WidthInCells<1 || Grid.HeightInCells<1)return;
            cell=Grid.PosToCell(gameObject);
            if(!preview && !Grid.IsValidCell(cell))return;
            animator=GetComponent<KBatchedAnimController>();
            try {
                var view=Game.Instance.gameObject.AddOrGet<TerrainArtView>();
                if(!view.Add(this))return;
                owner=view;
                if(animator!=null)animator.enabled=false;
            } catch(Exception e) {
                Detach();
                UnityEngine.Debug.LogWarning("[OxygenOptional] Terrain sketch: "+e);
            }
        }
        void Detach() {
            if(owner!=null)owner.Remove(this);
            owner=null;
        }
        protected override void OnCmpDisable() {Detach();base.OnCmpDisable();}
        protected override void OnCleanUp() {Detach();base.OnCleanUp();}
    }

    // One dispatcher per game, active only while a plan or the cursor exists.
    // It never enumerates the game's buildings or intercepts BuildTool.Update.
    internal sealed class TerrainArtView : MonoBehaviour {
        readonly TerrainArtLayer[] layers=new TerrainArtLayer[2];
        int count;
        RectTransform root;
        Vector2 origin;
        float zoom;
        internal bool Add(TerrainArtMarker marker) {
            int i=marker.wall?0:1;
            if(layers[i]==null)layers[i]=new TerrainArtLayer(marker.wall,layers[1-i]);
            if(!layers[i].Add(marker))return false;
            count++; enabled=true;
            return true;
        }
        internal void Remove(TerrainArtMarker marker) {
            layers[marker.wall?0:1].Remove(marker);
            if(--count<=0)enabled=false;
        }
        void Hide() {
            if(root!=null && root.gameObject.activeSelf)root.gameObject.SetActive(false);
        }
        void OnDisable(){Hide();}
        void OnDestroy() {
            if(root!=null)Destroy(root.gameObject);
            foreach(var item in layers)if(item!=null)item.Dispose();
        }
        void LateUpdate() {
            var camera=Game.MainCamera;
            if(count==0 || camera==null || GameScreenManager.Instance==null || ClusterManager.Instance==null ||
                Grid.WidthInCells<=0 || Grid.HeightInCells<=0) {Hide();return;}
            var target=GameScreenManager.Instance.ssOverlayCanvas;
            var canvas=target==null?null:target.transform as RectTransform;
            if(canvas==null){Hide();return;}
            var area=GridVisibleArea.GetVisibleArea();
            int l=Math.Max(0,area.Min.x),b=Math.Max(0,area.Min.y);
            int r=Math.Min(Grid.WidthInCells-1,area.Max.x),t=Math.Min(Grid.HeightInCells-1,area.Max.y);
            if(l>r || b>t){Hide();return;}
            if(root==null) {
                root=Controls.Rect(canvas,"OO-Terrain",0,0,Grid.WidthInCells,Grid.HeightInCells);
                root.anchorMin=root.anchorMax=Vector2.one*.5f;root.pivot=Vector2.zero;
                root.SetAsFirstSibling();zoom=0;
                foreach(var item in layers)if(item!=null)item.ResetView();
            }
            int world=ClusterManager.Instance.activeWorldId;
            bool show=false;
            // Both layers must see the same cursor position before either draws.
            foreach(var item in layers)if(item!=null)item.SyncCursor();
            foreach(var item in layers)if(item!=null)
                show|=item.Update(root,l>>4,b>>4,r>>4,t>>4,world);
            Vector2 point;
            if(!show || !ColonyOverlayView.Project(camera,canvas,Vector3.zero,out point)) {Hide();return;}
            float size=canvas.rect.height/(2f*camera.orthographicSize);
            if(!(size>0) || float.IsInfinity(size)){Hide();return;}
            if(zoom==0 || !origin.Equals(point)) { root.localPosition=point;origin=point; }
            if(zoom!=size){ root.localScale=new Vector3(size,size,1);zoom=size; }
            if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
        }
    }

    internal sealed class TerrainArtLayer {
        readonly Texture2D atlas;
        readonly bool wall;
        readonly TerrainArtCells cells;
        readonly List<TerrainArtGraphic> batches=new List<TerrainArtGraphic>();
        TerrainArtMarker cursor;
        int world=-1,left,bottom,right,top;
        internal TerrainArtLayer(bool wall,TerrainArtLayer other) {
            cells=new TerrainArtCells(Grid.WidthInCells,Grid.HeightInCells);
            atlas=NaturalTerrainArt.Load(wall);
            this.wall=wall;
            if(other!=null)cells.Join(other.cells);
        }
        internal void ResetView(){batches.Clear();world=-1;}
        internal void Dispose(){UnityEngine.Object.Destroy(atlas);}
        internal bool Add(TerrainArtMarker marker) {
            if(!marker.preview)return cells.Add(marker.cell);
            cursor=marker;
            return true;
        }
        internal void Remove(TerrainArtMarker marker) {
            if(!marker.preview)cells.Remove(marker.cell);
            else if(ReferenceEquals(marker,cursor)) {cursor=null;cells.Cursor(-1,false);}
        }
        internal void SyncCursor() {
            if(cursor!=null) {
                int cell=Grid.PosToCell(cursor.gameObject);
                var tint=cursor.animator==null?new Color32(255,255,255,255):cursor.animator.TintColour;
                cells.Cursor(Grid.IsValidCell(cell)?cell:-1,tint.g!=0 || tint.b!=0);
            }
        }
        internal bool Update(RectTransform root,int l,int b,int r,int t,int id) {
            if(!cells.Dirty && world==id && l==left && b==bottom && r==right && t==top)return cells.visible.Count!=0;
            world=id;left=l;bottom=b;right=r;top=t;
            cells.Collect(l,b,r,t,id,Grid.WorldIdx);
            int n=0;
            for(int i=0;i<cells.visible.Count;i+=TerrainArtGraphic.Limit,n++) {
                if(n==batches.Count) {
                    var rt=Controls.Rect(root,atlas.name,0,0,Grid.WidthInCells,Grid.HeightInCells);
                    // A wall added after the soil (including a later batch)
                    // must still render behind the foreground stroke.
                    if(wall)rt.SetAsFirstSibling();
                    rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.zero;
                    rt.anchoredPosition=Vector2.zero;
                    batches.Add(rt.gameObject.AddComponent<TerrainArtGraphic>());
                }
                batches[n].Show(atlas,cells.visible,i,wall);
            }
            for(;n<batches.Count;n++)batches[n].gameObject.SetActive(false);
            return cells.visible.Count!=0;
        }
    }

    internal sealed class TerrainArtGraphic : Graphic {
        internal const int Limit=15000;
        Texture atlas;
        List<TerrainArtCells.Stamp> stamps;
        int start;
        float overhang;
        public override Texture mainTexture {get{return atlas!=null?atlas:base.mainTexture;}}
        internal void Show(Texture image,List<TerrainArtCells.Stamp> source,int offset,bool wall=false) {
            raycastTarget=false;
            if(atlas!=image){atlas=image;SetMaterialDirty();}
            stamps=source;start=offset;
            // The two original gutters total about seven texels at a straight join.
            overhang=(wall?2.25f:6f)/TerrainArtCells.Side;
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            if(stamps==null)return;
            const int stride=TerrainArtCells.Pitch,slots=TerrainArtCells.Slots;
            const float scale=1f/(stride*slots),span=TerrainArtCells.Side*scale;
            int end=Math.Min(start+Limit,stamps.Count);
            for(int i=start;i<end;i++) {
                var s=stamps[i];
                float u=(s.slot%slots*stride+TerrainArtCells.Guard)*scale;
                float v=1-(s.slot/slots*stride+TerrainArtCells.Guard)*scale;
                var ink=s.tone==0?new Color32(243,226,154,255):s.tone==1?new Color32(255,253,246,255):new Color32(255,104,95,255);
                int p=mesh.currentVertCount;
                // Move only the facing endpoints. Preserve both outlines and
                // the full UVs so the irregular soil edge laps over the wall.
                int t=s.trim;
                float x=s.x,y=s.y,d=overhang;
                mesh.AddVert(new Vector3(x-((t&64)!=0?d:0),y-((t&32)!=0?d:0)),ink,new Vector2(u,v-span));
                mesh.AddVert(new Vector3(x-((t&128)!=0?d:0),y+1+((t&1)!=0?d:0)),ink,new Vector2(u,v));
                mesh.AddVert(new Vector3(x+1+((t&4)!=0?d:0),y+1+((t&2)!=0?d:0)),ink,new Vector2(u+span,v));
                mesh.AddVert(new Vector3(x+1+((t&8)!=0?d:0),y-((t&16)!=0?d:0)),ink,new Vector2(u+span,v-span));
                mesh.AddTriangle(p,p+1,p+2);mesh.AddTriangle(p,p+2,p+3);
            }
        }
    }
}
