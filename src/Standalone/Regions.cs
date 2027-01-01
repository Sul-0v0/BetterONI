using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace NewEffects {
    // Match the simulation's interpolation interval. These two surfaces belong
    // to the mod, and are needed before the main camera draws the map.
    internal sealed class FrameBlend : IDisposable {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly FieldInfo MaterialField=typeof(TextureLerper).GetField("Material",Private);
        TextureLerper blend;
        Texture2D bound;
        RenderTexture last;
        Camera camera;
        Material pass;
        bool reset=true,canReuse;
        int settled;
        internal void Suspend() {reset=true;settled=0;}
        internal static float NativeAmount() {
            var native=(Material)MaterialField.GetValue(PropertyTextures.instance.lerpers[(int)PropertyTextures.Property.Liquid]);
            return native.GetFloat(WaterProperty.Lerp);
        }
        internal Texture Next(Texture2D input,bool changed,float amount) {
            if(blend!=null && !ReferenceEquals(input,bound))Dispose();
            if(blend==null) {
                bound=input;
                blend=new TextureLerper(input,"ClassicLiquid_"+input.GetInstanceID(),input.filterMode,input.format);
                camera=(Camera)typeof(TextureLerper).GetField("textureCam",Private).GetValue(blend);
                pass=(Material)MaterialField.GetValue(blend);
                canReuse=pass.shader!=null && pass.shader.name=="Klei/LerpEffect";
            }
            // These are private lerpers. Between two complete, identical buffer
            // writes and the next change there is no need to swap their targets
            // or update their camera/material. Native interpolation still runs.
            if(settled==2 && !changed && amount==1f) {
                if(last!=null && last.IsCreated())return last;
                settled=0;
            }
            var result=blend.Update();
            if(!reset && amount!=1f && (last==null || !last.IsCreated()))Suspend();
            float fraction=reset?1f:amount;
            pass.SetFloat(WaterProperty.Lerp,fraction);
            camera.enabled=false;
            // Update swaps two private map buffers. Both must have been fully
            // overwritten with this exact input before we can omit a draw.
            // A fractional step, lost target or changed byte breaks the streak.
            var target=result as RenderTexture;
            bool complete=canReuse && fraction==1f && target!=null;
            if(changed || !complete)settled=0;
            camera.Render();
            if(complete)settled++;
            last=target;
            reset=false;
            return result;
        }
        public void Dispose() {
            if(blend==null)return;
            foreach(string key in new[]{"cameraGO","meshGO","mesh","Material"}) {
                var field=typeof(TextureLerper).GetField(key,Private);
                if(field!=null)UnityEngine.Object.Destroy(field.GetValue(blend) as UnityEngine.Object);
            }
            var buffers=(RenderTexture[])typeof(TextureLerper).GetField("BlendTextures",Private).GetValue(blend);
            foreach(var buffer in buffers)if(buffer!=null)UnityEngine.Object.Destroy(buffer);
            blend=null;bound=null;last=null;
            Suspend();
        }
    }
    // Paired captures on 722606 and 766861: Liquid.rgb on U58 is
    // Substance.colour. Liquid.a (fill) and LiquidData (colour, heat)
    // are supplied by the simulation. Keep the simulation and globals intact.
    internal sealed class Pigments : IDisposable {
        static readonly BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        static readonly FieldInfo External=typeof(PropertyTextures).GetField("externallyUpdatedTextures",Private);
        const int Liquid=(int)PropertyTextures.Property.Liquid;
        readonly Color32[] colors=new Color32[65536];
        internal readonly bool[] Liquids=new bool[65536];
        TextureLerper source;
        Texture2D current,raw,materialData;
        internal Texture2D Styles {get;private set;}
        internal Texture2D Calibration {get;private set;}
        internal bool Changed {get;private set;}
        internal bool LevelsChanged {get;private set;}
        public Texture2D Input {get{return raw;}}
        internal bool Stale {
            get {
                // PropertyTextures.OnReset can replace the entire texture array
                // while the previous Unity objects are still alive.
                return source!=null && (current==null || raw==null || Calibration==null ||
                    source!=PropertyTextures.instance.lerpers[Liquid]);
            }
        }
        public Pigments() {
            foreach(var e in ElementLoader.elements) {
                if(e==null || !e.IsLiquid || e.substance==null)continue;
                Liquids[e.idx]=true;
                colors[e.idx]=e.substance.colour;
            }
        }
        // Both optical passes must see the user's chosen color on each side.
        // Otherwise a U58 metal picks up its own modern highlights at a seam.
        void EnsureStyles() {
            if(materialData==null) {
                materialData=((Texture2D[])External.GetValue(PropertyTextures.instance))[(int)PropertyTextures.Property.MaterialData];
                if(materialData==null || !materialData.isReadable || materialData.format!=TextureFormat.RGBA32 ||
                   materialData.width!=current.width || materialData.height!=current.height)
                    throw new NotSupportedException("Unexpected liquid material input");
            }
            if(Styles==null) {
                Styles=new Texture2D(current.width,current.height,TextureFormat.RGBA32,false,true);
                Styles.name="Selected liquid materials";
                Styles.hideFlags=HideFlags.HideAndDontSave;
                Styles.filterMode=FilterMode.Point;
                Styles.wrapMode=current.wrapMode;
            }
        }
        static bool Same(Color32 a,Color32 b) {
            return a.r==b.r && a.g==b.g && a.b==b.b && a.a==b.a;
        }
        internal void Update(int l,int b,int r,int t,bool[] legacy,bool mixed,byte[] cells) {
            var props=PropertyTextures.instance;
            if(props==null || props.lerpers==null || props.lerpers[Liquid]==null)
                throw new InvalidOperationException("Missing Liquid lerper");
            bool initialize=current==null;
            if(initialize) {
                source=props.lerpers[Liquid];
                current=((Texture2D[])External.GetValue(props))[Liquid];
                if(current==null || !current.isReadable || current.format!=TextureFormat.RGBA32 ||
                   current.width!=Grid.WidthInCells || current.height!=Grid.HeightInCells || current.mipmapCount!=1)
                    throw new NotSupportedException("Unexpected Liquid input");
                raw=new Texture2D(current.width,current.height,TextureFormat.RGBA32,false);
                raw.name="Substance colors";
                raw.hideFlags=HideFlags.HideAndDontSave;
                raw.filterMode=current.filterMode;
                raw.wrapMode=current.wrapMode;
                Calibration=new Texture2D(current.width,current.height,TextureFormat.RGBA32,false);
                Calibration.hideFlags=HideFlags.HideAndDontSave;
                Calibration.filterMode=FilterMode.Bilinear;
                Calibration.wrapMode=current.wrapMode;
                // The first frame must cover the entire world, including paused camera jumps.
                l=b=0;r=current.width;t=current.height;
            }
            bool stylesChanged=mixed && Styles==null;
            if(mixed)EnsureStyles();
            // All three maps use the same bounds and element. Keep uploads
            // independent so a color change alone never invalidates fill.
            var src=current.GetRawTextureData<Color32>();
            var dst=raw.GetRawTextureData<Color32>();
            var levels=Calibration.GetRawTextureData<Color32>();
            var nativeStyles=mixed?materialData.GetRawTextureData<Color32>():src;
            var styles=mixed?Styles.GetRawTextureData<Color32>():dst;
            bool changed=initialize,levelsChanged=initialize;
            int width=current.width,stride=r-l+2;
            for(int y=b;y<t;y++) for(int c=y*width+l,end=y*width+r,i=(y-b+1)*stride+1;c<end;c++,i++) {
                // Reuse the geometry snapshot. Only a classic cell needs
                // its exact color index. The first update seeds the entire
                // map, outside the snapshot as well.
                byte kind=initialize?WaterRegions.Native:cells[i];
                ushort index=initialize || kind==WaterRegions.Classic?Grid.ElementIdx[c]:(ushort)0;
                bool classic=initialize?legacy[index]:kind==WaterRegions.Classic;
                if(mixed) {
                    var style=classic?new Color32(2,0,0,0):nativeStyles[c];
                    if(!Same(styles[c],style)) {
                        styles[c]=style;
                        stylesChanged=true;
                    }
                }
                Color32 value=default(Color32);
                if(initialize?Liquids[index]:kind!=WaterRegions.Native) {
                    value=src[c];
                    if(classic) {
                        byte fill=value.a;
                        value=colors[index];
                        value.a=fill;
                    }
                }
                var old=dst[c];
                // Neutral heat measures the optical response to unit and zero
                // input together. Seed even empty cells on the first frame.
                if(initialize || old.a!=value.a) {
                    levels[c]=new Color32(255,0,0,value.a);
                    levelsChanged=true;
                }
                if(Same(old,value))continue;
                dst[c]=value;
                changed=true;
            }
            if(stylesChanged)Styles.Apply(false,false);
            if(changed)raw.Apply(false,false);
            if(levelsChanged)Calibration.Apply(false,false);
            Changed=changed;
            LevelsChanged=levelsChanged;
        }
        public void Dispose() {
            if(raw!=null) UnityEngine.Object.Destroy(raw);
            if(Styles!=null) UnityEngine.Object.Destroy(Styles);
            if(Calibration!=null) UnityEngine.Object.Destroy(Calibration);
        }
    }
    // Partition the native world quad. Both shaders see world-space UVs and the
    // original layer, depth and render queue. Never overdraw the two liquids.
    internal sealed class WaterRegions : IDisposable {
        Signals signals=new Signals();
        readonly WaterCubes owner;
        readonly Shader nativeShader;
        readonly MeshRenderer renderer;
        readonly MeshFilter filter, oldFilter;
        readonly Mesh source, split, overlay;
        internal readonly MeshRenderer OldRenderer;
        internal Pigments PigmentMap=new Pigments();
        readonly int[] indices;
        readonly float z;
        readonly bool[] legacy;
        readonly List<Vector3> v=new List<Vector3>(),normal=new List<Vector3>();
        readonly List<Vector4> tangent=new List<Vector4>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> one=new List<int>(),two=new List<int>();
        int left,bottom,right,top;
        byte[] previous=new byte[0],cells=new byte[0];
        readonly byte[] columns;
        bool active, full, bands, mixed;
        Texture2D contact;
        int w,h;
        internal int SelectedCells {get;private set;}
        internal int Quads {get{return v.Count/4;}}
        internal static bool Supports(WaterCubes water) {
            if(water==null || water.waterRenderer==null || water.material==null)return false;
            var shared=water.waterRenderer.sharedMaterial;
            return shared!=null && shared.shader!=null && shared.shader==water.material.shader &&
                   shared.shader.name=="Klei/Liquid";
        }
        internal WaterRegions(WaterCubes water,Material old,ICollection<SimHashes> ids) {
            owner=water;
            renderer=water.waterRenderer;
            nativeShader=renderer.sharedMaterial.shader;
            filter=renderer.GetComponent<MeshFilter>();
            source=filter.sharedMesh;
            w=Grid.WidthInCells;h=Grid.HeightInCells;
            columns=new byte[w];
            var verts=source.vertices;
            indices=source.triangles;
            if(verts.Length!=4 || indices.Length!=6 || source.subMeshCount!=1 ||
                verts[0].x!=0 || verts[0].y!=0 || verts[3].x!=w || verts[3].y!=h)
                throw new NotSupportedException("Unexpected world liquid mesh");
            z=verts[0].z;
            legacy=new bool[65536];
            foreach(var e in ElementLoader.elements)
                if(e!=null && e.IsLiquid && ids.Contains(e.id))legacy[e.idx]=true;
            var go=new GameObject("Independent water surface");
            // Moono renders only the native WaterCubes surface on its liquid
            // layer. A second renderer there disappears in the main camera,
            // even though standalone captures work. Use the normal world layer.
            go.layer=0;
            go.transform.SetParent(renderer.transform,false);
            overlay=new Mesh {name="Classic liquid surface",hideFlags=HideFlags.HideAndDontSave};
            overlay.MarkDynamic();
            oldFilter=go.AddComponent<MeshFilter>();
            oldFilter.sharedMesh=overlay;
            OldRenderer=go.AddComponent<MeshRenderer>();
            OldRenderer.enabled=false;
            OldRenderer.sharedMaterial=old;
            OldRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            OldRenderer.receiveShadows=false;
            OldRenderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            OldRenderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            split=new Mesh {name="Remaining water surface",hideFlags=HideFlags.HideAndDontSave};
            split.MarkDynamic();
        }

        void Quad(int x0,int y0,int x1,int y1,bool old) {
            if(x1<=x0 || y1<=y0)return;
            int start=v.Count;
            var t=old?two:one;
            for(int i=0;i<4;i++){
                int x=(i&1)==0?x0:x1, y=(i&2)==0?y0:y1;
                v.Add(new Vector3(x,y,z));uv.Add(new Vector2((float)x/w,(float)y/h));
                normal.Add(Vector3.back);tangent.Add(new Vector4(0,1,0,-1));
            }
            for(int i=0;i<6;i++)t.Add(start+indices[i]);
        }
        bool IsOld(int cell) {return legacy[Grid.ElementIdx[cell]];}
        internal const byte Native=0, Classic=1;
        const byte Crest=2, Border=3, OpaqueBorder=4;
        static byte ModernCell(int c) {
            var substance=Grid.Element[c].substance;
            return substance!=null && substance.IsOpaqueLiquid?OpaqueBorder:Border;
        }
        // Capture only the four states relevant to geometry. The one-cell rim
        // includes every neighbor read by Region and the diagonal wall mask.
        // Color, liquid level and temperature continue to update independently.
        bool ReadCells(int l,int b,int r,int t) {
            bool dirty=!active || l!=left || b!=bottom || r!=right || t!=top;
            int stride=r-l+2,count=stride*(t-b+2);
            if(cells.Length<count)cells=new byte[count+256];
            if(dirty)Array.Clear(cells,0,count);
            int start=Math.Max(0,l-1),end=Math.Min(w,r+1);
            for(int y=Math.Max(0,b-1);y<Math.Min(h,t+1);y++) {
                int i=(y-b+1)*stride+(start-l+1);
                for(int c=y*w+start,limit=y*w+end;c<limit;c++,i++) {
                    ushort idx=Grid.ElementIdx[c];
                    byte kind=legacy[idx]?Classic:PigmentMap.Liquids[idx]?ModernCell(c):Native;
                    if(cells[i]==kind)continue;
                    cells[i]=kind;
                    dirty=true;
                }
            }
            return dirty;
        }
        byte Region(int i,int stride) {
            byte kind=cells[i];
            if(kind==Classic)return Classic;
            bool side=cells[i-stride]==Classic || cells[i+stride]==Classic ||
                      cells[i-1]==Classic || cells[i+1]==Classic;
            if(kind==Native)return side?Crest:Native;
            // Cover the adjacent modern cell too. Corners contribute to the
            // filter only if the liquids connect, never through two solid tiles.
            if(side)return kind;
            bool west=cells[i-1]!=Native,east=cells[i+1]!=Native;
            for(int dy=-1;dy<=1;dy+=2) {
                int row=i+dy*stride;
                bool along=cells[row]!=Native;
                if(((west || along) && cells[row-1]==Classic) ||
                   ((east || along) && cells[row+1]==Classic))return kind;
            }
            return Native;
        }
        Texture2D ContactMap(bool mixed,bool changed) {
            if(!mixed) {
                if(contact!=null)UnityEngine.Object.Destroy(contact);
                contact=null;
                return null;
            }
            bool upload=contact==null;
            if(upload) {
                contact=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
                contact.filterMode=FilterMode.Bilinear;
                contact.wrapMode=TextureWrapMode.Clamp;
                contact.hideFlags=HideFlags.HideAndDontSave;
            } else if(!changed)return contact;
            var dst=contact.GetRawTextureData<Color32>();
            int i=0,stride=right-left+2;
            for(int y=bottom;y<top;y++)for(int x=left;x<right;x++) {
                byte kind=previous[i++], blocked=0;
                int c=y*w+x;
                if(kind==Classic || kind>=Border) {
                    // A diagonal contact may be real in a neighboring pool
                    // but hidden from this cell by two walls or empty cells.
                    int p=(y-bottom+1)*stride+(x-left+1);
                    bool west=x>0 && cells[p-1]==Native;
                    bool east=x+1<w && cells[p+1]==Native;
                    if(west || east) {
                        if(y>0 && cells[p-stride]==Native)
                            blocked|=(byte)((west?1:0)|(east?2:0));
                        if(y+1<h && cells[p+stride]==Native)
                            blocked|=(byte)((west?4:0)|(east?8:0));
                    }
                }
                var value=kind==Classic?new Color32(255,0,0,blocked):
                    kind>=Border?new Color32(0,255,(byte)(kind==OpaqueBorder?255:0),blocked):default(Color32);
                var old=dst[c];
                if(old.r==value.r && old.g==value.g && old.b==value.b && old.a==value.a)continue;
                dst[c]=value;
                upload=true;
            }
            if(upload)contact.Apply(false,false);
            return contact;
        }
        // A later patch can take over the water surface even while no U58
        // liquid is in view. Never replace its mesh on the next camera pan.
        // The game draws owner.material, the captures use sharedMaterial.
        bool OwnsSurface() {
            if(owner==null || renderer==null || owner.waterRenderer!=renderer || filter==null ||
               source==null || filter.sharedMesh!=(active?split:source) || nativeShader==null)return false;
            var shared=renderer.sharedMaterial;
            return shared!=null && shared.shader==nativeShader &&
                   owner.material!=null && owner.material.shader==nativeShader;
        }
        internal bool Refresh() {
            if(!OwnsSurface()) {SelectedCells=0; Restore(); return false;}
            if(!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
               CameraController.Instance==null || Grid.WidthInCells!=w || Grid.HeightInCells!=h) {
                SelectedCells=0; Restore(); return true;
            }
            var area=GridVisibleArea.GetVisibleArea();
            int l=Math.Max(0,area.Min.x-3),r=Math.Min(w,area.Max.x+4);
            int b=Math.Max(0,area.Min.y-3),t=Math.Min(h,area.Max.y+4);
            if(l>=r || b>=t) {SelectedCells=0; Restore(); return true;}
            // Common case for a rare liquid: one cheap lookup per visible cell,
            // no edge calculation, mesh rebuild, camera pass or screen textures.
            bool changed=l!=left || b!=bottom || r!=right || t!=top;
            if(!active || changed) {
                bool found=false;
                for(int y=b;y<t && !found;y++) for(int c=y*w+l,end=y*w+r;c<end;c++)
                    if(IsOld(c)) {found=true;break;}
                if(!found) {SelectedCells=0; Restore(); return true;}
            }
            if(PigmentMap.Stale) {
                // The two private lerpers bind their input only at construction.
                // Replace both maps together and seed calibration across the world.
                signals.Dispose();
                PigmentMap.Dispose();
                signals=new Signals();
                PigmentMap=new Pigments();
            }
            bool dirty=ReadCells(l,b,r,t);
            bool entire=full,vertical=bands;
            if(dirty) {
                int count=(r-l)*(t-b);
                if(previous.Length<count)previous=new byte[count+256];
                left=l;bottom=b;right=r;top=t;
                int k=0,n=0,stride=r-l+2;
                entire=vertical=true;
                mixed=false;
                Array.Clear(columns,l,r-l);
                for(int y=b;y<t;y++) {
                    int i=(y-b+1)*stride+1;
                    for(int x=l;x<r;x++,i++) {
                        if(cells[i]==Classic)n++;
                        else if(cells[i]!=Native) {entire=false;columns[x]|=2;}
                        byte val=Region(i,stride);
                        if(val>=Border)mixed=true;
                        if(val!=Native)columns[x]|=1;
                        if(columns[x]==3)vertical=false;
                        if(previous[k]!=val)changed=true;
                        previous[k++]=val;
                    }
                }
                SelectedCells=n;
                if(n==0) {Restore();return true;}
            }
            PigmentMap.Update(l,b,r,t,legacy,mixed,cells);
            // Preserve the established seam update cadence. A change to an
            // unlabelled neighbor alone does not rebuild the contact texture.
            var mask=ContactMap(mixed,changed || !active);
            if(!signals.Prepare(Camera.main,source,renderer,PigmentMap,OldRenderer.sharedMaterial,mask))
                throw new InvalidOperationException("Private water pass failed");
            if(active && !changed && full==entire && bands==vertical)return true;
            full=entire;bands=vertical;
            v.Clear();uv.Clear();tangent.Clear();normal.Clear();one.Clear();two.Clear();
            // Side-by-side pools can use the original vertical UV span. This
            // avoids edge interpolation rounding from a separate quad per row.
            if(!entire && vertical) {
                int start=0;
                bool old=false;
                for(int x=l;x<r;x++) {
                    bool next=columns[x]==1;
                    if(next==old)continue;
                    Quad(start,0,x,h,old);
                    start=x;old=next;
                }
                Quad(start,0,old?r:w,h,old);
                if(old)Quad(r,0,w,h,false);
            } else {
                Quad(0,0,w,b,false);Quad(0,t,w,h,false);
                Quad(0,b,l,t,false);Quad(r,b,w,t,false);
                // Use the game's original single world quad in an entirely U58
                // viewport. Split only when both versions must be drawn together.
                int k=0;
                for(int y=b;!entire && y<t;y++) {
                    int x0=l;
                    bool last=previous[k++]!=Native;
                    for(int x=l+1;x<r;x++) {
                        bool which=previous[k++]!=Native;
                        if(which==last)continue;
                        Quad(x0,y,x,y+1,last);last=which;x0=x;
                    }
                    Quad(x0,y,r,y+1,last);
                }
                if(entire && one.Count==0) {
                    // The U60 draw command needs a valid empty submesh.
                    Quad(l,b,r,t,true);
                }
            }
            Assign(split,one);
            if(!entire)Assign(overlay,two);
            oldFilter.sharedMesh=entire?source:overlay;
            if(!active) {
                // A camera callback during either capture could have installed
                // another mod's mesh after the initial ownership check.
                if(!OwnsSurface()) {SelectedCells=0; Restore(); return false;}
                active=true;
                filter.sharedMesh=split;
                OldRenderer.enabled=true;
            }
            return true;
        }
        void Assign(Mesh m,List<int> tris) {
            m.Clear();
            if(v.Count>=65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);m.SetUVs(0,uv);m.SetUVs(1,uv);
            m.SetNormals(normal);m.SetTangents(tangent);
            m.SetTriangles(tris,0,false);
            m.bounds=source.bounds;
        }
        void Restore() {
            signals.Suspend();
            if(!active)return;
            ContactMap(false,false);
            if(filter!=null && filter.sharedMesh==split)filter.sharedMesh=source;
            if(OldRenderer!=null)OldRenderer.enabled=false;
            active=false;
        }
        public void Dispose() {
            Restore();
            ContactMap(false,false);
            signals.Dispose();
            PigmentMap.Dispose();
            if(OldRenderer!=null) UnityEngine.Object.Destroy(OldRenderer.gameObject);
            if(split!=null) UnityEngine.Object.Destroy(split);
            if(overlay!=null) UnityEngine.Object.Destroy(overlay);
        }
    }
}

