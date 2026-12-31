using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

class LiquidTests {
    const int W=Grid.WidthInCells,H=Grid.HeightInCells;
    static readonly SimHashes[] choices={SimHashes.Classic,SimHashes.OtherClassic};
    static readonly PropertyTextures props=PropertyTextures.instance;
    static readonly WaterCubes now=new WaterCubes(),prior=new WaterCubes();
    static readonly Material view=new Material(),referenceView=new Material();
    static NewEffects.WaterRegions renderer;
    static Reference.WaterRegions reference;
    static int frame,draws,captures,oldDraws,oldCaptures;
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
    static void Step(float fraction=1f,float dt=.016f) {
        ++frame;
        Time.unscaledTime+=dt;
        props.lerpers[0].SetAmount(fraction);
        Shader.state=new Texture();
        Camera.mapDraws=Camera.screenDraws=0;
        reference.Refresh();
        oldDraws+=Camera.mapDraws;
        oldCaptures+=Camera.screenDraws;
        int expected=Camera.screenDraws;
        Camera.mapDraws=Camera.screenDraws=0;
        renderer.Refresh();
        draws+=Camera.mapDraws;
        captures+=Camera.screenDraws;
        Check(Camera.screenDraws==expected,"screen pass count");
        Check(renderer.SelectedCells==reference.SelectedCells && renderer.Quads==reference.Quads,"counts");
        Check(renderer.OldRenderer.enabled==reference.OldRenderer.enabled,"visibility");
        CompareMesh(now.waterRenderer,prior.waterRenderer);
        if(!renderer.OldRenderer.enabled)return;
        Check(view.textures["_State"]==Shader.state,"current temperature texture");
        CompareMesh(renderer.OldRenderer,reference.OldRenderer);
        CompareMap(renderer.PigmentMap.Input,reference.PigmentMap.Input,"pigment");
        CompareMap(renderer.PigmentMap.Styles,reference.PigmentMap.Styles,"styles");
        CompareMap((Texture2D)view.textures["_Contact"],(Texture2D)referenceView.textures["_Contact"],"contact");
        var s=Field<object>(renderer,"signals");
        var r=Field<object>(reference,"signals");
        CompareMap(Field<Texture2D>(s,"calibration"),Field<Texture2D>(r,"calibration"),"calibration");
        foreach(var key in new[]{"pigment","levels"}) {
            var a=Field<Camera>(Field<object>(s,key),"camera").targetTexture;
            var b=Field<Camera>(Field<object>(r,key),"camera").targetTexture;
            Check(a.created && a.pixels.SequenceEqual(b.pixels),"alternating "+key+" map");
        }
        foreach(var key in new[]{"_Modern","_MainTex","_Solid"}) {
            var a=(RenderTexture)view.textures[key];
            Check(a.created && a.width==Screen.width && a.height==Screen.height &&
                a.format==((RenderTexture)referenceView.textures[key]).format,"screen format and size");
        }
    }
    static void Stable() {
        Empty();Step();
        Check(Camera.mapDraws==0 && Camera.screenDraws==0,"empty");
        Cell(at(10,8),1,220);Cell(at(11,8),3,180);
        for(int i=0;i<100;i++)Step();
        Check(draws==4 && oldDraws==200 && captures==300,"static mixed pool");
        Console.WriteLine("PASS 100 settled mixed frames: map draws {0} -> {1}, screen draws {2} -> {3}",oldDraws,draws,oldCaptures,captures);
        Step(.5f);
        Check(Camera.mapDraws==2,"fractional steps always draw");
        Step();Step();Step();
        props[0].pixels[at(11,8)].g++;
        Step();Check(Camera.mapDraws==1,"color-only invalidation");
        Step();Step();
        props[0].pixels[at(10,8)].a--;
        Step();Check(Camera.mapDraws==2,"fill invalidates both");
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
        var s=Field<object>(renderer,"signals");
        var calibration=Field<Texture2D>(s,"calibration");
        var fill=(RenderTexture)view.textures["_Fill"];
        Check(!old.created && fill.pixels[0].a==25 && calibration.pixels[at(W-1,H-1)].a==155,"rebind both maps across entire world");
        fill.created=false;
        replacement[0].pixels[0].a=160;
        renderer.Refresh();
        Check(((RenderTexture)view.textures["_Fill"]).pixels[0].a==160,"lost source before partial step");
        Console.WriteLine("PASS stock texture reset, off-camera calibration and lost interpolation source");
    }
    static void Run() {
        for(ushort i=0;i<5;i++) ElementLoader.elements[i]=new Element{idx=i,id=(SimHashes)i,IsLiquid=i>0,
            substance=new Substance{IsOpaqueLiquid=i==3,colour=new Color32((byte)(i*9),0,25,255)}};
        renderer=new NewEffects.WaterRegions(now,view,choices);
        reference=new Reference.WaterRegions(prior,referenceView,choices);
        Stable();Lifecycle();Randomized();
        Empty();Cell(0,1,1);Cell(1,2,255);Step();
        reference.Dispose();ResetInputs();renderer.Dispose();
        Check(RenderTexture.released==RenderTexture.allocated,"unreleased screens");
        Console.WriteLine("PASS {0} frames, native/split/overlay mesh, UV, triangles, input and contact bytes, all screen buffers released",frame);
    }
}
