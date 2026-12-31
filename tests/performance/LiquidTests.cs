using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

class LiquidTests {
    const int W=Grid.WidthInCells,H=Grid.HeightInCells;
    static readonly SimHashes[] choices={SimHashes.Classic,SimHashes.OtherClassic};
    static readonly PropertyTextures props=PropertyTextures.instance;
    static readonly WaterCubes now=new WaterCubes();
    static readonly Material view=new Material();
    static NewEffects.WaterRegions renderer;
    static int frame,draws,captures,reads,updates,lookups,writes;
#if COMPARE
    static readonly WaterCubes prior=new WaterCubes();
    static readonly Material referenceView=new Material();
    static Reference.WaterRegions reference;
    static int oldDraws,oldCaptures,oldReads,oldUpdates,oldLookups,oldWrites;
#endif
    static int at(int x,int y) {return x+y*W;}
    static void Check(bool ok,string label) {
        if(!ok)throw new Exception("frame "+frame+" "+label);
    }
    static void Cell(int c,int id,int a) {
        Grid.ElementIdx[c]=(ushort)id;
        Grid.Element[c]=ElementLoader.elements[id];
        props[0].pixels[c]=new Color32((byte)(5+id),7,8,(byte)a);
        props[1].pixels[c]=new Color32((byte)(id+1),11,12,(byte)id);
    }
    static void Area(int x,int y,int u,int v) {
        GridVisibleArea.area.Min.x=x;GridVisibleArea.area.Min.y=y;
        GridVisibleArea.area.Max.x=u;GridVisibleArea.area.Max.y=v;
    }
    static void Empty() {
        Area(0,0,W-1,H-1);
        for(int c=0;c<W*H;c++)Cell(c,0,0);
    }
    static T Field<T>(object obj,string name) {
        return (T)obj.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(obj);
    }
    // Deterministic fixture for source archives, calibrated against 503bbf2.
    static ulong checksum=14695981039346656037UL;
    static void Record(int value) {checksum=unchecked((checksum^(uint)value)*1099511628211UL);}
    static void Record(MeshRenderer target) {
        var mesh=target.GetComponent<MeshFilter>().sharedMesh;
        Record(mesh.vertices.Length);Record(mesh.triangles.Length);
        foreach(var v in mesh.vertices) {Record(v.x.GetHashCode());Record(v.y.GetHashCode());Record(v.z.GetHashCode());}
        foreach(var uv in mesh.uv) {Record(uv.x.GetHashCode());Record(uv.y.GetHashCode());}
        foreach(var i in mesh.triangles)Record(i);
    }
    static void Record(Color32[] pixels) {
        Record(pixels==null?0:pixels.Length);
        if(pixels!=null)foreach(var c in pixels)Record(c.r | c.g<<8 | c.b<<16 | c.a<<24);
    }
#if COMPARE
    static void CompareMesh(MeshRenderer a,MeshRenderer b) {
        var x=a.GetComponent<MeshFilter>().sharedMesh;
        var y=b.GetComponent<MeshFilter>().sharedMesh;
        Check(x.vertices.SequenceEqual(y.vertices) && x.uv.SequenceEqual(y.uv) && x.triangles.SequenceEqual(y.triangles),"mesh positions, UV or triangles");
    }
    static void CompareMap(Texture2D a,Texture2D b,string label) {
        if(a==null || b==null) {Check(a==b,label);return;}
        Check(a.pixels.Length==b.pixels.Length,label);
        for(int i=0;i<a.pixels.Length;i++) {
            var x=a.pixels[i];var y=b.pixels[i];
            if(x.r==y.r && x.g==y.g && x.b==y.b && x.a==y.a)continue;
            throw new Exception(string.Format("frame {0} {1} at ({2},{3}): RGBA {4},{5},{6},{7} vs {8},{9},{10},{11}; uploads {12} vs {13}",
                frame,label,i%W,i/W,x.r,x.g,x.b,x.a,y.r,y.g,y.b,y.a,a.uploads,b.uploads));
        }
    }
#endif
    static void Step(float fraction=1f,float dt=.016f) {
        ++frame;
        Time.unscaledTime+=dt;
        props.lerpers[0].SetAmount(fraction);
        Shader.state=new Texture();
#if COMPARE
        RenderTexture.writes=0;
        Grid.ElementIdx.reads=TextureLerper.updates=Shader.lookups=0;
        Camera.mapDraws=Camera.screenDraws=0;
        reference.Refresh();
        oldReads+=Grid.ElementIdx.reads;
        oldUpdates+=TextureLerper.updates;
        oldLookups+=Shader.lookups;
        oldDraws+=Camera.mapDraws;
        oldCaptures+=Camera.screenDraws;
        oldWrites+=RenderTexture.writes;
        int expected=Camera.screenDraws;
#endif
        RenderTexture.writes=0;
        Grid.ElementIdx.reads=TextureLerper.updates=Shader.lookups=0;
        Camera.mapDraws=Camera.screenDraws=0;
        Check(renderer.Refresh(),"unexpected surface replacement");
        reads+=Grid.ElementIdx.reads;
        updates+=TextureLerper.updates;
        lookups+=Shader.lookups;
        draws+=Camera.mapDraws;
        captures+=Camera.screenDraws;
        writes+=RenderTexture.writes;
        Record(Camera.screenDraws);Record(renderer.SelectedCells);Record(renderer.Quads);
        Record(now.waterRenderer);
#if COMPARE
        Check(Camera.screenDraws==expected,"screen pass count");
        Check(renderer.SelectedCells==reference.SelectedCells && renderer.Quads==reference.Quads,"counts");
        Check(renderer.OldRenderer.enabled==reference.OldRenderer.enabled,"visibility");
        CompareMesh(now.waterRenderer,prior.waterRenderer);
#endif
        if(!renderer.OldRenderer.enabled)return;
        Check(view.textures["_State"]==Shader.state,"current temperature texture");
        Record(renderer.OldRenderer);
        Record(renderer.PigmentMap.Input.pixels);
        Record(renderer.PigmentMap.Styles==null?null:renderer.PigmentMap.Styles.pixels);
        Record(((Texture2D)view.textures["_Contact"]).pixels);
        Record(renderer.PigmentMap.Calibration.pixels);
        var s=Field<object>(renderer,"signals");
#if COMPARE
        CompareMesh(renderer.OldRenderer,reference.OldRenderer);
        CompareMap(renderer.PigmentMap.Input,reference.PigmentMap.Input,"pigment");
        CompareMap(renderer.PigmentMap.Styles,reference.PigmentMap.Styles,"styles");
        CompareMap((Texture2D)view.textures["_Contact"],(Texture2D)referenceView.textures["_Contact"],"contact");
        var r=Field<object>(reference,"signals");
        var cal=reference.PigmentMap.GetType().GetProperty("Calibration",BindingFlags.NonPublic|BindingFlags.Instance);
        CompareMap(renderer.PigmentMap.Calibration,cal!=null?(Texture2D)cal.GetValue(reference.PigmentMap,null):Field<Texture2D>(r,"calibration"),"calibration");
#endif
        foreach(var key in new[]{"pigment","levels"}) {
            var a=Field<Camera>(Field<object>(s,key),"camera").targetTexture;
            Check(a.created,"missing map");
            Record(a.pixels);
#if COMPARE
            var b=Field<Camera>(Field<object>(r,key),"camera").targetTexture;
            Check(a.pixels.SequenceEqual(b.pixels),"alternating "+key+" map");
#endif
        }
        foreach(var key in new[]{"_Modern","_MainTex","_Solid"}) {
            var a=(RenderTexture)view.textures[key];
            Record((int)a.format);
            Check(a.created && a.width==Screen.width && a.height==Screen.height,"screen size");
#if COMPARE
            Check(a.format==((RenderTexture)referenceView.textures[key]).format,"screen format");
#endif
        }
    }
    static void Stable() {
        Empty();Step();
        Check(Camera.mapDraws==0 && Camera.screenDraws==0,"empty");
        Cell(at(10,8),1,220);Cell(at(11,8),3,180);
        for(int i=0;i<100;i++)Step();
        Check(draws==4 && captures==300 && updates==4 && reads<=41000 && lookups<=19 && writes==0,"static mixed pool");
#if COMPARE
        Check((oldDraws==4 || oldDraws==200) && reads<oldReads && oldWrites==300,"static work");
        Console.WriteLine("PASS redundant active target assignments after normal camera restoration {0} -> {1}",oldWrites,writes);
        Console.WriteLine("PASS 100 settled mixed frames: map draws {0} -> {1}, screen draws {2} -> {3}",oldDraws,draws,oldCaptures,captures);
        Console.WriteLine("PASS same frames: private lerper updates {0} -> {1}, grid index reads {2} -> {3}, mod string shader lookups {4} -> {5}",oldUpdates,updates,oldReads,reads,oldLookups,lookups);
#else
        Console.WriteLine("PASS archive fixture, 100 settled mixed frames: private lerper updates {0}, grid index reads {1}, mod string shader lookups {2}",updates,reads,lookups);
#endif
        var optics=Field<object>(Field<object>(renderer,"signals"),"optics");
        Check(!Field<Texture2D>(optics,"flags").isReadable && !Field<Texture2D>(optics,"neutral").isReadable,
            "constant maps discarded after upload");
        Step(.5f);
        Check(Camera.mapDraws==2,"fractional steps always draw");
        Step();Step();Step();
        int uploads=renderer.PigmentMap.Calibration.uploads;
        int pigment=renderer.PigmentMap.Input.uploads;
        props[1].pixels[at(11,8)].b++;
        Step();Check(Camera.mapDraws==0 && renderer.PigmentMap.Input.uploads==pigment,"style-only change");
        props[0].pixels[at(11,8)].g++;
        Step();Check(Camera.mapDraws==1 && renderer.PigmentMap.Calibration.uploads==uploads,"color-only invalidation");
        Step();Step();
        props[0].pixels[at(10,8)].a--;
        Step();Check(Camera.mapDraws==2 && renderer.PigmentMap.Calibration.uploads==uploads+1,"fill invalidates both");
        Step();Step();
        var cached=(RenderTexture)view.textures["_Fill"];
        cached.created=false;
        Step();Step();
        Check(Camera.mapDraws>0 && cached.created,"lost target");
        Cell(at(10,8),4,220);
        Step(.2f);
        Cell(at(11,8),2,180);
        Step(.3f);
        Console.WriteLine("PASS full and fractional interpolation, live heat, pigment, alpha, material and lost map target");
    }
    static void Lifecycle() {
        var first=(RenderTexture)view.textures["_MainTex"];
        var third=(RenderTexture)view.textures["_Modern"];
        Cell(at(11,8),0,0);Step();
        Check(third.created && Camera.screenDraws==2,"short gap in contact");
        Step(1,.26f);
        Check(!third.created && first.created,"drop contact buffer alone");
        Area(19,1,21,10);Step();
        Check(first.created && !renderer.OldRenderer.enabled && Camera.screenDraws==0,"pan out");
        Area(8,6,12,9);Step(.3f);
        Check(view.textures["_MainTex"]==first && Camera.mapDraws==2,"pan back and redraw");
        Area(19,1,21,10);Step();Step(1,.26f);
        Check(!first.created,"idle limit");
        Area(0,0,W,H);Step();
        first=(RenderTexture)view.textures["_MainTex"];
        Screen.width=3840;Screen.height=2160;
        Area(-30,-30,-10,-10);Step();
        Check(!first.created,"hidden resize");
        Area(0,0,W,H);Step();
        first=(RenderTexture)view.textures["_MainTex"];
        Empty();Step();
        Check(!first.created,"4K idle budget");
        Screen.width=1920;Screen.height=1080;
        Console.WriteLine("PASS contact loss, pan, return, resize, idle expiry and 4K limit");
    }
    static void Randomized() {
        // All center-neighborhood combinations of air, classic and native.
        // Cycle clear and opaque native material independently.
        Empty();
        for(int pattern=0;pattern<19683;pattern++) {
            int n=pattern;
            for(int i=0;i<9;i++) {
                int id=n%3;
                if(id==2 && (i&1)==0)id=3;
                Cell(at(11+i%3,6+i/3),id,220);n/=3;
            }
            Step();
        }
        Console.WriteLine("PASS all 19683 three-state 3x3 patterns with clear/opaque native cells");
        var random=new Random(173);
        for(int i=0;i<1200;i++) {
            if(i%37==0)Empty();
            if(i%4==0) {
                int x=random.Next(-3,W+3),y=random.Next(-3,H+3);
                Area(x,y,x+random.Next(1,W),y+random.Next(1,H));
            }
            for(int j=0;j<random.Next(20);j++)Cell(random.Next(W*H),random.Next(5),random.Next(256));
            Step(i%5==0 ? (float)random.NextDouble() : 1f);
        }
        Console.WriteLine("PASS 1200 deterministic changes in viewport, world edges, levels, materials and interpolation");
    }
    static int Main() {
        try {Run();return 0;} catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
    static void SurfaceOwnership() {
        Empty();
        Cell(at(11,8),1,220);
        var unsupported=new WaterCubes();
        Check(NewEffects.WaterRegions.Supports(unsupported),"initial native shader");
        unsupported.material.shader.name="Custom/Liquid";
        Check(!NewEffects.WaterRegions.Supports(unsupported),"reject initial foreign shader");
        unsupported.waterRenderer.sharedMaterial=new Material {shader=new Shader{name="Klei/Liquid"}};
        Check(!NewEffects.WaterRegions.Supports(unsupported),"reject mismatched draw shader");
        unsupported.material=null;
        Check(!NewEffects.WaterRegions.Supports(unsupported),"reject missing material");
        for(int takeover=0;takeover<7;takeover++) {
            var water=new WaterCubes();
            var native=water.waterRenderer;
            var filter=native.GetComponent<MeshFilter>();
            var original=filter.sharedMesh;
            var foreign=new Mesh();
            using(var trial=new NewEffects.WaterRegions(water,new Material(),choices)) {
                if(takeover!=0 && takeover!=6) {
                    Check(trial.Refresh() && trial.OldRenderer.enabled,"start classic layer");
                    native.enabled=false;
                    Camera.mapDraws=Camera.screenDraws=0;
                    Check(trial.Refresh() && !trial.OldRenderer.enabled && filter.sharedMesh==original &&
                        Camera.mapDraws+Camera.screenDraws==0,"temporarily disabled water");
                    native.enabled=true;
                    native.gameObject.activeInHierarchy=false;
                    Check(trial.Refresh() && !trial.OldRenderer.enabled,"temporarily hidden water");
                    if(takeover==5)filter.sharedMesh=foreign;
                    native.gameObject.activeInHierarchy=true;
                    native.sharedMaterial=new Material{shader=water.material.shader};
                    if(takeover!=5)Check(trial.Refresh() && trial.OldRenderer.enabled,"matching shader clone");
                }
                switch(takeover) {
                    case 0:case 1:filter.sharedMesh=foreign;break;
                    case 2:native.sharedMaterial.shader=new Shader();break;
                    case 3:water.material=new Material();break;
                    case 4:water.waterRenderer=new WaterCubes().waterRenderer;break;
                    case 6:Camera.onCapture=delegate {filter.sharedMesh=foreign;};break;
                }
                Camera.mapDraws=Camera.screenDraws=0;
                Check(!trial.Refresh() && !trial.OldRenderer.enabled,"yield on takeover "+takeover);
                Camera.onCapture=null;
                if(takeover!=6)Check(Camera.mapDraws+Camera.screenDraws==0,"no draws after takeover");
            }
            Check(filter.sharedMesh==(takeover<2 || takeover>=5?foreign:original),"never overwrite a replacement mesh");
        }
        Console.WriteLine("PASS initial shader refusal, temporary hide/resume, compatible clone, foreign mesh before/during drawing, during hide and camera callback, shader/renderer takeover");
    }
    static void ResetInputs() {
        var old=(RenderTexture)view.textures["_MainTex"];
        Area(0,0,2,2);
        Cell(at(W-1,H-1),1,70);
        // Simulate PropertyTextures.OnReset with old references still alive.
        var replacement=PropertyTextures.instance=new PropertyTextures();
        replacement[0].pixels[0].a=25;
        replacement[0].pixels[at(W-1,H-1)].a=155;
        replacement.lerpers[0].SetAmount(.4f);
        renderer.Refresh();
        var calibration=renderer.PigmentMap.Calibration;
        var fill=(RenderTexture)view.textures["_Fill"];
        Check(!old.created && fill.pixels[0].a==25 && calibration.pixels[at(W-1,H-1)].a==155,"rebind both maps across entire world");
        fill.created=false;
        replacement[0].pixels[0].a=160;
        renderer.Refresh();
        Check(((RenderTexture)view.textures["_Fill"]).pixels[0].a==160,"lost source before partial step");
        Console.WriteLine("PASS stock texture reset, off-camera calibration and lost interpolation source");
    }
    static void CaptureState() {
        var water=new WaterCubes();
        var native=water.waterRenderer;
        var mesh=native.GetComponent<MeshFilter>().sharedMesh;
        var priorTarget=new RenderTexture(37,23,0,RenderTextureFormat.ARGBFloat);
        var changed=new RenderTexture(45,29,0,RenderTextureFormat.ARGBFloat);
        using(var signal=new NewEffects.WaterSignal()) {
            Func<RenderTexture> run=delegate {return signal.Capture(Camera.main,mesh,native,props[0],0);};
            try {
                RenderTexture.active=priorTarget;
                GL.sRGBWrite=true;
                RenderTexture.writes=0;
                Camera.onCapture=delegate {
                    Check(run()==null,"no recursion");
                    GL.sRGBWrite=false;
                };
                Check(run()!=null && RenderTexture.writes==0 && RenderTexture.active==priorTarget && GL.sRGBWrite,
                    "already restored non-null target");
                Camera.onCapture=delegate {RenderTexture.active=changed;GL.sRGBWrite=false;};
                Check(run()!=null && RenderTexture.writes==2 && RenderTexture.active==priorTarget && GL.sRGBWrite,
                    "restore changed target and color space");
                RenderTexture.writes=0;
                Camera.onCapture=delegate {GL.sRGBWrite=false;throw new Exception("simulated render failure");};
                Check(run()==null && RenderTexture.writes==1 && RenderTexture.active==priorTarget && GL.sRGBWrite,
                    "force restoration on render failure");
                Camera.onCapture=delegate {RenderTexture.active=changed;GL.sRGBWrite=false;throw new Exception("simulated render failure");};
                Check(run()==null && RenderTexture.writes==3 && RenderTexture.active==priorTarget && GL.sRGBWrite &&
                    Debug.simulatedWarnings==1,"failed render changing target and warning deduplication");
                var camera=Field<Camera>(signal,"camera");
                Check(!camera.enabled && camera.targetTexture==null && !Field<MeshRenderer>(signal,"draw").enabled,
                    "camera and mesh reset after exception");
                bool threw=false;
                Camera.onCapture=delegate {RenderTexture.active=changed;GL.sRGBWrite=false;RenderTexture.throwOnBind=true;};
                try {run();} catch(InvalidOperationException e) {threw=e.Message=="simulated binding failure";}
                RenderTexture.throwOnBind=false;
                Check(threw && GL.sRGBWrite && camera.targetTexture==null,"color state restored after target setter throws");
                Camera.onCapture=null;
                RenderTexture.active=null;
                RenderTexture.writes=0;
                Check(run()!=null && RenderTexture.writes==0,"reentry guard released and null target left alone");
            } finally {
                Camera.onCapture=null;
                RenderTexture.throwOnBind=false;
                RenderTexture.active=null;
                GL.sRGBWrite=false;
            }
        }
        Console.WriteLine("PASS same, null and changed bindings, render/setter failures, camera reset, color state and reentry");
    }
    static void Run() {
        for(ushort i=0;i<5;i++) ElementLoader.elements[i]=new Element{idx=i,id=(SimHashes)i,IsLiquid=i>0,
            substance=new Substance{IsOpaqueLiquid=i==3,colour=new Color32((byte)(i*9),0,25,255)}};
        renderer=new NewEffects.WaterRegions(now,view,choices);
#if COMPARE
        reference=new Reference.WaterRegions(prior,referenceView,choices);
#endif
        Stable();Lifecycle();Randomized();
        Empty();Cell(0,1,1);Cell(1,2,255);Step();
#if COMPARE
        reference.Dispose();
#endif
        Check(checksum==0xD96078E9AE0DC3A1UL,"503bbf2 fixture mismatch "+checksum.ToString("X16"));
        Console.WriteLine("PASS 503bbf2 fixture checksum {0:X16}",checksum);
        ResetInputs();renderer.Dispose();
        PropertyTextures.instance=props;
        SurfaceOwnership();
        CaptureState();
        Check(RenderTexture.released==RenderTexture.allocated,"unreleased screens");
        Console.WriteLine("PASS {0} frames, native/split/overlay mesh, UV, triangles, input and contact bytes, all screen buffers released",frame);
    }
}
