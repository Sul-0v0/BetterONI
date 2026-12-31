using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using OxygenOptional;
using UnityEngine;

// Bind the real postfix once. The measured loop has no reflection-based test calls.
namespace HarmonyLib {
    delegate void CameraPatch(CameraController camera,bool panning=false,bool left=false,
        bool right=false,bool up=false,bool down=false);
    class Harmony {
        public CameraPatch Frame;
        public void Patch(MethodInfo original,HarmonyMethod postfix) {
            if(original?.Name!="NormalCamUpdate") throw new Exception("Unexpected camera hook");
            Frame=postfix.method.CreateDelegate<CameraPatch>();
        }
    }
    class HarmonyMethod {
        public MethodInfo method;
        public HarmonyMethod(Type type,string name) {
            method=type.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static);
        }
    }
    static class AccessTools {
        public static FieldInfo Field(Type type,string name)=>type.GetField(name);
        public static MethodInfo DeclaredMethod(Type type,string name)=>type.GetMethod(name);
    }
}
namespace UnityEngine {
    static class Time { public static float unscaledDeltaTime=1f/60f; }
    static class Screen { public static int width=1000,height=800; }
    static class Input {
        public static bool held=true;
        public static bool GetMouseButton(int button)=>held && button==0;
    }
    static class Debug {
        public static int warnings;
        public static void LogWarning(string message){ warnings++; }
    }
    static class Mathf {
        public static int Clamp(int v,int min,int max)=>Math.Clamp(v,min,max);
        public static float Clamp(float v,float min,float max)=>Math.Clamp(v,min,max);
        public static float Clamp01(float v)=>Math.Clamp(v,0,1);
        public static float Abs(float v)=>Math.Abs(v);
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Sqrt(float v)=>MathF.Sqrt(v);
    }
    readonly record struct Vector2(float x,float y);
    readonly record struct Rect(float xMin,float yMin,float xMax,float yMax);
    readonly record struct Vector3(float x,float y,float z=0) {
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
    }
}
static class DragAssist { public static object Active=new object(); }
class CameraController {
    public bool DisableUserCameraControl,FreeCameraEnabled,isTargetPosSet;
    public object followTarget,activeFadeRoutine;
    public CameraController baseCamera=>this;
    public CameraController transform=>this;
    public Vector3 position=new(100,100,-100);
    public float keyPanningSpeed=1,OrthographicSize=20;
    public static bool IsMouseOverGameWindow=true;
    public void NormalCamUpdate(){}
    public Vector3 ViewportToWorldPoint(Vector3 p)=>position+
        new Vector3((p.x-.5f)*OrthographicSize*2*Screen.width/Screen.height,(p.y-.5f)*OrthographicSize*2);
    public void SetPosition(Vector3 p)=>position=p;
}
class ClusterManager {
    public static ClusterManager Instance=new();
    public ClusterManager activeWorld=>this;
    public Vector2 minimumBounds=new(0,0),maximumBounds=new(200,200);
}
class KScreenManager {
    public static KScreenManager Instance=new();
    public List<KScreen> screenStack=new();
}
class KScreen {
    public bool modal,active=true,broken;
    public bool IsModal()=>broken ? throw new Exception("Invalid screen") : modal;
    public bool IsScreenActive()=>active;
}
static class KInputManager {
    public static bool isFocused=true,currentControllerIsGamepad,isMousePosLocked;
    public static Vector3 mouse;
    public static int reads;
    public static Vector3 GetMousePos(){ reads++; return mouse; }
}

public static class Tests {
    static readonly Harmony patch=new();
    static readonly CameraController camera=new();
    static int checks;
    static void Check(bool ok,string reason) {
        checks++;
        if(!ok) throw new InvalidOperationException(reason);
    }
    static void Near(float actual,float wanted,string reason) {
        Check(Math.Abs(actual-wanted)<.0001f,$"{reason}: expected {wanted}, got {actual}");
    }
    static void Reset(float x=100,float y=100)=>camera.position=new(x,y,-100);
    static void Pan(float x,float y,float dt=1f/60f) {
        KInputManager.mouse=new(x,y);
        Time.unscaledDeltaTime=dt;
        patch.Frame(camera);
    }
    static Vector3 pos=>camera.position;
    static void CameraChecks() {
        DragEdgePan.Install(patch,3,100);
        Pan(500,400); Pan(30,775); Pan(1000,799); Pan(0,-1); Pan(0,0,0);
        Check(pos==new Vector3(100,100,-100),"idle, boundary, outside and zero dt");
        Pan(999,400); Near(pos.x,101,"right"); Near(pos.z,-100,"z");
        Pan(0,400); Near(pos.x,100,"left");
        Pan(500,799); Near(pos.y,101,"up"); Pan(500,0); Near(pos.y,100,"down");
        Pan(15,400); Near(pos.x,99.5f,"half band"); Reset();
        Pan(0,0); Near((pos.x-100)*(pos.x-100)+(pos.y-100)*(pos.y-100),1,"diagonal speed"); Reset();
        Pan(999,400,1f/120); Near(pos.x,100.5f,"120 fps"); Reset();
        Pan(999,400,2); Near(pos.x,110,"hitch cap"); Reset();
        camera.keyPanningSpeed=.75f; camera.OrthographicSize=10;
        Pan(999,400); Near(pos.x,100.375f,"native speed & zoom"); Reset();
        camera.keyPanningSpeed=1; camera.OrthographicSize=20;
        DragEdgePan.Install(patch,1,25);
        Pan(999,400); Near(pos.x,100.25f,"min speed"); Pan(10,400); Near(pos.x,100.25f,"min range"); Reset();
        DragEdgePan.Install(patch,10,200);
        Pan(999,400); Near(pos.x,102,"max speed"); Pan(50,400); Near(pos.x,101,"max range"); Reset();
        DragEdgePan.Install(patch,3,100);
        float previous=0;
        for(int i=29;i>=0;i--) {
            Reset(); Pan(i,400); float step=100-pos.x;
            Check(step>previous && step<=1,"progressive acceleration");
            previous=step;
        }
        Reset(175,100); Pan(999,400); Near(pos.x,175.05f,"world right");
        Pan(999,400); Near(pos.x,175.05f,"hold right");
        Reset(24,100); Pan(0,799); Near(pos.x,24,"world left"); Check(pos.y>100,"other axis remains free");
        Reset(100,19); Pan(500,0); Near(pos.y,19,"world bottom");
        Reset(100,181); Pan(500,799); Near(pos.y,181,"world top"); Reset();
        KInputManager.mouse=new(999,400);
        void Blocked(string label) { patch.Frame(camera); Near(pos.x,100,label); }
        camera.followTarget=new object(); Blocked("follow"); camera.followTarget=null;
        camera.isTargetPosSet=true; Blocked("target"); camera.isTargetPosSet=false;
        camera.FreeCameraEnabled=true; Blocked("free camera"); camera.FreeCameraEnabled=false;
        camera.DisableUserCameraControl=true; Blocked("control disabled"); camera.DisableUserCameraControl=false;
        camera.activeFadeRoutine=new object(); Blocked("transition"); camera.activeFadeRoutine=null;
        var screens=KScreenManager.Instance.screenStack;
        screens.Add(new KScreen {modal=true}); screens.Add(new KScreen()); Blocked("modal");
        screens[0].active=false;
        DragAssist.Active=null; Blocked("ended"); DragAssist.Active=new object();
        Input.held=false; Blocked("released"); Input.held=true;
        patch.Frame(camera,left:true); patch.Frame(camera,right:true);
        patch.Frame(camera,up:true); patch.Frame(camera,down:true); Near(pos.x,100,"keyboard");
        patch.Frame(camera,panning:true); Near(pos.x,100,"pan gesture");
        KInputManager.isFocused=false; Blocked("focus lost"); KInputManager.isFocused=true;
        KInputManager.currentControllerIsGamepad=true; Blocked("controller"); KInputManager.currentControllerIsGamepad=false;
        CameraController.IsMouseOverGameWindow=false; Blocked("outside window"); CameraController.IsMouseOverGameWindow=true;
        KInputManager.isMousePosLocked=true; Blocked("locked"); KInputManager.isMousePosLocked=false;
        patch.Frame(camera); Near(pos.x,101,"resumed"); Pan(500,400); Near(pos.x,101,"no drift"); Reset();
        Check(Debug.warnings==0,"camera disabled unexpectedly");
    }
    static void PlacementChecks() {
        var safe=new Rect(20,100,980,700);
        Vector2 Fit(float x,float y,float rx,float ry,float mx=-500,float my=-500)=>
            DragPlacement.Fit(safe,new(x,y),new(rx,ry),new(60,12),new(mx,my));
        Check(Fit(500,400,5,5)==new Vector2(500,400),"retain stock centre");
        Check(Fit(-100,900,500,400)==new Vector2(210,600),"centre on visible part");
        Check(Fit(9000,-1000,1,1)==new Vector2(920,112),"outside viewport");
        Check(Fit(500,400,2,2,500,400)==new Vector2(500,432),"avoid cursor above");
        Check(Fit(500,688,2,2,500,700)==new Vector2(420,688),"avoid hint left");
        Check(Fit(80,688,2,2,80,700)==new Vector2(80,530),"avoid hint below");
        Check(Fit(600,300,2,2,500,400)==new Vector2(600,432),"avoid reverse drag hint");
        Check(Fit(-5000,5000,10000,10000)==new Vector2(500,400),"oversize box");
        safe=new Rect(20,100,980,200);
        Check(Fit(80,188,2,2,80,188)==new Vector2(310,188),"short viewport, space only on the right");
        var rng=new Random(259026);
        float Next(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
        var screens=new (int w,int h)[] {(800,600),(1280,720),(1920,1080),(1080,1920),
            (3440,1440),(5120,1440),(3840,2160),(7680,4320)};
        foreach(var (w,h) in screens) for(int i=0;i<8192;i++) {
            // Reserve random left/right panels and top/bottom HUD. The production
            // caller scales the glyph bounds to fit before invoking Fit.
            safe=new Rect(Next(0,w*.25f),Next(0,h*.2f),Next(.7f*w,w),Next(.8f*h,h));
            var centre=new Vector2(Next(-2*w,3*w),Next(-2*h,3*h));
            var radius=new Vector2(i%4==0?.01f:Next(.1f,w*8),i%4==1?.01f:Next(.1f,h*8));
            var half=new Vector2(Next(4,Math.Min(360,(safe.xMax-safe.xMin)/2-1)),Next(5,72));
            var mouse=(i%6) switch {
                0=>new Vector2(0,h-1), 1=>new Vector2(w-1,0), 2=>centre,
                3=>new Vector2(safe.xMin+half.x,safe.yMin+half.y),
                4=>new Vector2(safe.xMax-half.x,safe.yMax-half.y),
                _=>new Vector2(Next(0,w),Next(0,h))
            };
            var p=DragPlacement.Fit(safe,centre,radius,half,mouse);
            const float eps=.001f;
            if(!(p.x-half.x>=safe.xMin-eps && p.x+half.x<=safe.xMax+eps &&
                 p.y-half.y>=safe.yMin-eps && p.y+half.y<=safe.yMax+eps))
                throw new Exception($"Label outside HUD {w}x{h} case {i}: {p}, {half}, {safe}");
            bool room=mouse.y+2*half.y+20<=safe.yMax-eps || mouse.x-2*half.x-20>=safe.xMin+eps ||
                mouse.y-2*half.y-158>=safe.yMin+eps || mouse.x+2*half.x+170<=safe.xMax-eps;
            if(room && p.x+half.x>mouse.x-15 && p.x-half.x<mouse.x+165 &&
               p.y+half.y>mouse.y-150 && p.y-half.y<mouse.y+12)
                throw new Exception($"Hint covered at {w}x{h} case {i}: {mouse} {p}");
        }
    }
    static float Frames(int count) {
        float checksum=0;
        for(int i=0;i<count;i++) {
            Pan((i&1)==0 ? 999 : 0,400);
            var p=DragPlacement.Fit(new(20,100,980,700),new(i%2100-500,600),new(2500,1),
                new(64,12),new(500,600));
            checksum+=p.x+p.y+pos.x;
        }
        return checksum;
    }
    static void CheckAllocations() {
        Frames(8192);
        long start=GC.GetAllocatedBytesForCurrentThread();
        float sum=Frames(65536);
        long active=GC.GetAllocatedBytesForCurrentThread()-start;
        Check(sum>0 && active==0,$"Placement + edge pan allocated {active} bytes");
        DragAssist.Active=null;
        int reads=KInputManager.reads;
        start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<65536;i++) patch.Frame(camera);
        long idle=GC.GetAllocatedBytesForCurrentThread()-start;
        Check(KInputManager.reads==reads && idle==0,$"Inactive camera allocated {idle} bytes or read the mouse");
        DragAssist.Active=new object();
    }
    public static string Run() {
        checks=0;
        CameraChecks();
        PlacementChecks();
        CheckAllocations();
        var screens=KScreenManager.Instance.screenStack;
        screens.Add(new KScreen {broken=true});
        Pan(999,400); Pan(999,400);
        Check(Debug.warnings==1 && pos.x==100,"one warning and stop");
        screens.Clear();
        Pan(999,400); Near(pos.x,100,"stay disabled for session");
        typeof(DragEdgePan).GetField("disabled",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,false);
        Debug.warnings=0;
        return $"PASS {checks} drag checks, 65536 random HUD placements across 8 viewports, "+
            "65536 active and 65536 idle frames with zero managed bytes in the offline fixture";
    }
}
