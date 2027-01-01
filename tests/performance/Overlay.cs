using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using OxygenOptional;

// Run production overlay code against counters, without a game, GPU or live save.
public static class OverlayTests {
    const int Frames=10000;
    static void Check(bool ok,string message) {
        if(!ok) throw new Exception(message);
    }
    static T Bind<T>(string name) where T:Delegate =>
        typeof(ColonyOverlays).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).CreateDelegate<T>();
    static int Vertices(int batches) {
        int active=0,total=0;
        foreach(var graphic in Graphic.graphics) {
            if(!graphic.gameObject.activeSelf) continue; // Spare batches remain pooled.
            var mesh=graphic.Build();
            int vertices=mesh.currentVertCount;
            Check(vertices>0 && vertices<=60000,"UI batch limit or empty batch");
            Check(mesh.triangles*2==vertices && !graphic.raycastTarget,"Triangle count or input");
#if !BASELINE
            CheckTile((Texture2D)graphic.mainTexture,(int)mesh.first.x,(int)mesh.first.y);
#endif
            active++;
            total+=vertices;
        }
        Check(active==batches,$"Expected {batches} active batches, got {active}");
        return total;
    }
#if !BASELINE
    static bool Marked(int x,int y) {
        if(x<0 || y<0 || x>=Grid.WidthInCells || y>=Grid.HeightInCells) return false;
        int i=y*Grid.WidthInCells+x;
        return Grid.Visible[i]>20 && Grid.WorldIdx[i]==0 && Grid.Element[i].IsGas && Grid.Mass[i]>4;
    }
    // Each batch uses a single repeating texture. Sample its actual pixels at
    // the centre, corners, dash peaks and gaps against the first cell's neighbours.
    static void CheckTile(Texture2D tile,int x,int y) {
        Check(tile.wrapMode==TextureWrapMode.Mirror && tile.filterMode==FilterMode.Trilinear,"Tile filtering");
        Check(Marked(x,y),"Batch starts outside the visible gas");
        int n=tile.width;
        Color32 Sample(int i,int j)=>tile.pixels[j*n+i];
        var fill=Sample(n/2,n/2);
        Check(fill.r==144 && fill.g==255 && fill.b==80 && Math.Abs(fill.a-13)<=1,"Subtle green fill");
        void Edge(bool exposed,int column,int row,int dx,int dy) {
            Color32 At(int inward,int along)=>Sample(column+dx*inward+dy*along,row+dy*inward+dx*along);
            var peak=At(0,0);
            Check(At(0,n/4)==fill,"Dash gap");
            if(!exposed) { Check(peak==fill,"Shared edge marked"); return; }
            Check(peak.a==255 && peak.g==255 && peak.r==144 && peak.b==80,"Missing green dash");
            var rim=At(n/16,0);
            Check(rim.g<64 && rim.r<32 && rim.b<48 && rim.a>160 && rim.a<peak.a,"Dark inner rim");
            Check(At(n/8,0)==fill,"Rim extends too far into the cell");
        }
        Edge(!Marked(x-1,y),0,n/2,1,0);
        Edge(!Marked(x+1,y),n-1,n/2,-1,0);
        Edge(!Marked(x,y-1),n/2,0,0,1);
        Edge(!Marked(x,y+1),n/2,n-1,0,-1);
        if(Marked(x-1,y) && Marked(x,y-1))
            Check(Math.Abs(Sample(0,0).a-134)<=1 && Sample(n/8,n/8)==fill,"Interior grid dot");
    }
#endif
    public static string Run() {
        ColonyOverlays.Install(new HarmonyLib.Harmony(),new Settings());
        var screen=OverlayScreen.Instance;
        var owner=new GameObject();
        var menu=new UserMenuScreen();
        var oxygen=new OverlayModes.Oxygen();
        var foreign=new ToolParameterMenu.ToggleData("Other",ToolParameterMenu.ToggleState.On,true);
        oxygen.legendFilters=new[]{foreign};
        var info=new List<OverlayLegend.OverlayInfo>{new(){mode=OverlayModes.Oxygen.ID}};
#if BASELINE
        Bind<Action<OverlayScreen>>("AttachView")(screen);
        Bind<Action<OverlayModes.Mode,List<OverlayLegend.OverlayInfo>>>("OxygenLegend")(oxygen,info);
        var wire=Bind<Action<GameObject,UserMenuScreen>>("WireMenu");
#else
        var attach=Bind<Action<OverlayScreen,bool>>("AttachView");
        attach(screen,false);
        Check(screen.GetComponent<ColonyOverlayView>()==null,"Foreign overlay replacement");
        attach(screen,true);
        attach(screen,true);
        Check(screen.OnOverlayChanged.GetInvocationList().Length==2,"Duplicate screen listener");
        var legend=Bind<Action<OverlayModes.Mode,List<OverlayLegend.OverlayInfo>,bool>>("OxygenLegend");
        legend(oxygen,info,false);
        Check(oxygen.legendFilters.Length==1 && !info[0].isProgrammaticallyPopulated,"Foreign legend replacement");
        const string layer="STRINGS.UI.TOOLS.FILTERLAYERS.OO_HIGH_GAS.";
        Localization.language="en";
        legend(oxygen,info,true);
        Check(Strings.labels[layer+"NAME"]=="High Pressure" && Strings.labels[layer+"TOOLTIP"].Contains("Green dashes")
            && Strings.labels[layer+"TOOLTIP"].Contains("4 kg"),"English pressure legend");
        oxygen.legendFilters=new[]{foreign};
        Localization.language="zh_klei";
        legend(oxygen,info,true);
        legend(oxygen,info,true);
        Check(Strings.labels[layer+"NAME"]=="高压气体" && Strings.labels[layer+"TOOLTIP"].Contains("绿色虚线")
            && Strings.labels[layer+"TOOLTIP"].Contains("4 千克"),"Chinese pressure legend");
        var hook=Bind<Action<GameObject,UserMenuScreen,bool>>("WireMenu");
        Action<GameObject,UserMenuScreen> wire=(o,m)=>hook(o,m,true);
#endif
        Check(oxygen.legendFilters.Length==2 && oxygen.legendFilters[0]==foreign && foreign.IsOn,"Existing legend filter");
        var view=screen.GetComponent<ColonyOverlayView>();
        var late=typeof(ColonyOverlayView).GetMethod("LateUpdate",BindingFlags.NonPublic|BindingFlags.Instance)
            .CreateDelegate<Action>(view);
        int idle=0;
        for(int i=0;i<Frames;i++) if(view.enabled) { late(); idle++; }
        for(int i=0;i<1000;i++) wire(owner,menu);
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<Frames;i++) wire(owner,menu);
        long wireBytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        screen.Set(OverlayModes.Oxygen.ID);
        Check(view.enabled,"Oxygen disabled");
        late();
        Check(GridVisibleArea.scans==0,"Scanning with filter off");
        oxygen.legendFilters[1].IsOn=true;
        Array.Fill(Grid.Visible,(byte)255);
        Array.Fill(Grid.Element,new Element());
        Array.Fill(Grid.Mass,4.01f);
        late();
        var gas=Controls.roots["OO-HighGas"];
#if BASELINE
        int dense=Vertices(1);
#else
        int dense=Vertices(9);
#endif
        int dirty=Graphic.dirty;
        // Warm comparison paths and their runtime type initializers.
        for(int i=0;i<1000;i++) late();
        RectTransform.writes=0;
        bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<Frames;i++) { Time.unscaledTime=i/60f; late(); }
        long gasBytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        int gasWrites=RectTransform.writes;
        Check(Graphic.dirty==dirty,"Rebuilding static mesh");
        Game.MainCamera.offset=10;
        late();
        Check(gas.localPosition.x==10 && Graphic.dirty==dirty,"Pan without rebuild");
        Game.MainCamera.orthographicSize=3;
        late();
#if BASELINE
        Check(Graphic.dirty>dirty && gas.localScale.x==100,"Zoom across stripe threshold");
        Check(Vertices(1)==dense,"Baseline zoom coverage");
#else
        Check(Graphic.dirty==dirty && gas.localScale.x==100 && Vertices(9)==dense,"Zoom without rebuilding range");
#endif
        Array.Fill(Grid.Mass,4f);
        Time.unscaledTime++;
        late();
        Check(!gas.gameObject.activeSelf,"Exactly 4kg");
        Grid.Mass[0]=6; Grid.Visible[0]=20;
        Grid.Mass[1]=6; Grid.WorldIdx[1]=1;
        Grid.Mass[2]=6; Grid.Element[2]=new Element { IsGas=false };
        Time.unscaledTime++;
        late();
        Check(!gas.gameObject.activeSelf,"Fog, other world or solid");
        Grid.Visible[0]=255;
        Time.unscaledTime++;
        late();
        Check(gas.gameObject.activeSelf && Vertices(1)==4,"Reveal");
#if !BASELINE
        // A hydrogen bubble moves up two rows before the next frame, well
        // inside the former 125 ms poll interval. Only the last row is drawn.
        var publish=Bind<Action<bool>>("CellsUpdated");
        dirty=Graphic.dirty;
        Grid.Mass[0]=1.8f;
        Grid.Mass[256]=6;
        publish(false);
        late();
        Check(Graphic.dirty==dirty,"Skipped simulation callback");
        publish(true);
        Grid.Mass[256]=1.8f;
        Grid.Mass[512]=6;
        publish(true);
        late();
        Check(Graphic.dirty==dirty+1 && Vertices(1)==4,"Bubble should move in the same rendered frame");
        dirty=Graphic.dirty;
        publish(true);
        late();
        Check(Graphic.dirty==dirty,"Unchanged grid must reuse its mesh");
        Grid.Mass[512]=4f;
        publish(true);
        late();
        Check(!gas.gameObject.activeSelf,"Bubble at 4 kg leaves no outline");
        // Sixteen separated crosses, one for each possible set of neighbours.
        // The 16 centres and 32 arms all differ from adjacent cells.
        Array.Clear(Grid.Mass);
        for(int mask=0;mask<16;mask++) {
            int c=4+(mask%4)*5+(4+(mask/4)*5)*Grid.WidthInCells;
            Grid.Mass[c]=5;
            if((mask&1)!=0) Grid.Mass[c-1]=5;
            if((mask&2)!=0) Grid.Mass[c+1]=5;
            if((mask&4)!=0) Grid.Mass[c-Grid.WidthInCells]=5;
            if((mask&8)!=0) Grid.Mass[c+Grid.WidthInCells]=5;
        }
        Time.unscaledTime++;
        late();
        Check(Vertices(16)==48*4,"All 16 range tile variants");
#endif
        for(int i=0;i<Grid.Mass.Length;i++) Grid.Mass[i]=(i+i/256)%2==0?5:0;
        Grid.WorldIdx[1]=0; Grid.Element[2]=Grid.Element[0];
        Time.unscaledTime++;
        late();
        int total=Vertices(3);
        Check(total==32768*4,"Checkerboard coverage");
        screen.Set(OverlayModes.GasConduits.ID);
        var selected=SelectTool.Instance.selected=new KSelectable();
        var filter=selected.gameObject.AddComponent<ElementFilter>();
        var choice=selected.gameObject.AddComponent<Filterable>();
        selected.gameObject.AddComponent<Building>();
        late();
        var labels=Controls.roots["OO-FilterOutlets"];
        Check(view.enabled && !gas.gameObject.activeSelf && labels.gameObject.activeSelf,"Switch to labels");
        for(int i=0;i<1000;i++) late();
        RectTransform.writes=0;
        bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<Frames;i++) late();
        long labelBytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        int labelWrites=RectTransform.writes;
        choice.SelectedTag=new Tag("Hydrogen");
        late();
        Check(Controls.texts[0].text=="Hydrogen" && RectTransform.writes>labelWrites,"Filter update");
        RectTransform.writes=0;
        Game.MainCamera.offset++;
        late();
        Check(RectTransform.writes>0,"Label pan");
        screen.Set(OverlayModes.LiquidConduits.ID);
        late();
        Check(!labels.gameObject.activeSelf,"Wrong mode");
        screen.Set(default);
#if !BASELINE
        Check(idle==0 && !view.enabled,"Idle polling");
        Check(dense==36 && gasWrites==0 && labelWrites==0,"Unexpected geometry or transform writes");
        Check(wireBytes==0 && gasBytes==0 && labelBytes==0,$"Steady allocation: {wireBytes}/{gasBytes}/{labelBytes}");
        typeof(ColonyOverlayView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);
        Check(screen.OnOverlayChanged.GetInvocationList().Length==1,"Listener removal");
#endif
        return $"PASS offline overlay fixture, 256x256 dense vertices={dense}, checkerboard={total} in 3 batches, "+
            $"{Frames} idle callbacks={idle}, gas/label transform writes={gasWrites}/{labelWrites}, "+
            $"wire/gas/label allocated bytes={wireBytes}/{gasBytes}/{labelBytes}";
    }
}

namespace UnityEngine {
    class Object { public static void Destroy(object o){} }
    class Component {
        public GameObject gameObject=new();
        public T GetComponent<T>() where T:class =>gameObject.GetComponent<T>();
        public RectTransform transform=>gameObject.transform;
    }
    class MonoBehaviour:Component {
        bool active=true;
        public bool enabled {
            get=>active;
            set {
                if(active && !value) GetType().GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(this,null);
                active=value;
            }
        }
    }
    class GameObject {
        public RectTransform transform;
        public bool activeSelf=true;
        readonly Dictionary<Type,Component> parts=new();
        public T GetComponent<T>() where T:class=>parts.GetValueOrDefault(typeof(T)) as T;
        public T AddComponent<T>() where T:Component,new() {
            var part=new T {gameObject=this};
            parts.Add(typeof(T),part);
            return part;
        }
        public void SetActive(bool enabled)=>activeSelf=enabled;
    }
    class RectTransform:Component {
        public static int writes;
        public Vector2 anchorMin,anchorMax,pivot;
        public Vector2 anchoredPosition { set=>writes++; }
        public Vector2 sizeDelta { set=>writes++; }
        public Vector3 localPosition { get=>pos; set { pos=value; writes++; } }
        public Vector3 localScale { get=>scale; set { scale=value; writes++; } }
        Vector3 pos,scale; public Vector3 position=>pos;
        public RectTransform rect=>this;
        public float height=>600;
        public bool Contains(Vector2 p)=>true;
        public void SetAsFirstSibling(){}
    }
    static class RectTransformUtility {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform c,Vector3 p,Camera cam,out Vector2 point) {
            point=new(p.x,p.y); return true;
        }
    }
    class Camera {
        public float offset,orthographicSize=10;
        public Vector3 WorldToScreenPoint(Vector3 p)=>new(p.x+offset,p.y);
    }
    readonly record struct Vector2(float x,float y) {
        public static Vector2 zero=>new(); public static Vector2 one=>new(1,1);
        public static Vector2 operator*(Vector2 p,float n)=>new(p.x*n,p.y*n);
        public static implicit operator Vector3(Vector2 p)=>new(p.x,p.y);
    }
    readonly record struct Vector3(float x,float y,float z=0) { public static Vector3 zero=>new(); }
    static class Time { public static float unscaledTime; }
    static class Mathf {
        public static float Abs(float a)=>Math.Abs(a);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Ceil(float a)=>MathF.Ceiling(a);
        public static float Sign(float a)=>Math.Sign(a);
        public static float Clamp01(float a)=>Math.Clamp(a,0,1);
    }
    readonly record struct Color(float r,float g,float b,float a) {
        public static Color Lerp(Color a,Color b,float t) {
            t=Mathf.Clamp01(t);
            return new(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t,a.a+(b.a-a.a)*t);
        }
        static byte Byte(float v)=>(byte)MathF.Round(255*Mathf.Clamp01(v));
        public static implicit operator Color32(Color c)=>new(Byte(c.r),Byte(c.g),Byte(c.b),Byte(c.a));
    }
    readonly record struct Color32(byte r,byte g,byte b,byte a);
    class Texture {}
    enum TextureFormat { RGBA32 }
    enum TextureWrapMode { Repeat,Mirror }
    enum FilterMode { Trilinear }
    class Texture2D:Texture {
        public readonly int width;
        public Color32[] pixels;
        public Texture2D(int w,int h,TextureFormat f,bool m){ width=w; }
        public string name;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
        public void SetPixels32(Color32[] pixels){ this.pixels=pixels; }
        public void Apply(bool m,bool r){}
    }
}
namespace UnityEngine.UI {
    class Graphic:Component {
        public static int dirty;
        public static List<Graphic> graphics=new();
        public Graphic(){graphics.Add(this);}
        public bool raycastTarget=true;
        public Color color=>new();
        public virtual Texture mainTexture=>null;
        protected void SetVerticesDirty()=>dirty++;
        protected void SetMaterialDirty(){}
        protected virtual void OnPopulateMesh(VertexHelper mesh){}
        public VertexHelper Build() {
            var mesh=new VertexHelper();
            OnPopulateMesh(mesh);
            return mesh;
        }
    }
    class VertexHelper {
        public int currentVertCount,triangles;
        public Vector3 first;
        Vector3 origin;
        public void Clear(){currentVertCount=triangles=0;}
        public void AddVert(Vector3 p,Color32 c,Vector2 uv) {
            if(currentVertCount==0) first=p;
            if(currentVertCount++%4==0) origin=p;
#if BASELINE
            float density=Game.MainCamera.orthographicSize==3?4:1;
            if(uv.x!=(p.x-origin.x-p.y+origin.y)*density || uv.y!=.5f) throw new Exception("Stripe phase");
#else
            if(uv.x!=p.x-origin.x || uv.y!=p.y-origin.y) throw new Exception("Range tile phase");
#endif
        }
        public void AddTriangle(int a,int b,int c)=>triangles++;
    }
}
namespace HarmonyLib {
    class Harmony {
        public void Patch(string method,HarmonyMethod postfix=null,HarmonyMethod prefix=null){}
    }
    class HarmonyMethod {
        public HarmonyMethod(Type t,string n){}
        public int priority=0;
    }
    static class Priority { public const int Last=0; }
    static class AccessTools {
        public static FieldInfo Field(Type t,string name)=>t.GetField(name);
        public static string DeclaredMethod(Type t,string name,Type[] args=null)=>name;
    }
}
namespace TMPro {
    class TextMeshProUGUI {
        public string text;
        public float preferredWidth=>text.Length*10;
        public RectTransform rectTransform=new();
    }
    enum TextAlignmentOptions { Center }
    static class TMP_Settings { public static object defaultFontAsset=>null; }
}
class Controls {
    public static Dictionary<string,RectTransform> roots=new();
    public static List<TextMeshProUGUI> texts=new();
    public Controls(object font){}
    public static RectTransform Rect(RectTransform parent,string id,int x,int y,int w,int h) =>
        roots[id]=new RectTransform();
    public static TextMeshProUGUI Box(RectTransform parent,string id,int x,int y,int w,float h,Color c)=>new();
    public static Color RGB(int r,int g,int b)=>new();
    public static void Stretch(RectTransform rect){}
    public TextMeshProUGUI Text(RectTransform parent,string text,int x,int y,int w,float h,int size,Color c,bool b,TextAlignmentOptions a) {
        var label=new TextMeshProUGUI();
        texts.Add(label);
        return label;
    }
}
class DetailsScreen {
    public static DetailsScreen Instance=>null;
    public T GetComponentInChildren<T>(bool hidden) where T:class=>null;
}
class LocText { public object font=>null; }
class Settings { public int Get(string key)=>1; }
static class Entry { public static void Attempt(string name,Action work)=>work(); }
record struct HashedString(int id);
static class Strings {
    public static readonly Dictionary<string,string> labels=new();
    public static void Add(string key,string text)=>labels[key]=text;
}
static class Localization {
    public static string language="zh_klei";
    public static string GetCurrentLanguageCode()=>language;
}
class OverlayScreen:Component {
    public static OverlayScreen Instance=new();
    HashedString mode;
    public Action<HashedString> OnOverlayChanged=_=>{};
    public HashedString GetMode()=>mode;
    public void Set(HashedString m){ mode=m; OnOverlayChanged(m); }
}
class OverlayModes {
    public class Mode { public ToolParameterMenu.ToggleData[] legendFilters; }
    public class Oxygen:Mode { public static HashedString ID=new(1); }
    public class GasConduits:Mode { public static HashedString ID=new(2); }
    public class LiquidConduits:Mode { public static HashedString ID=new(3); }
}
class OverlayLegend { public class OverlayInfo { public HashedString mode; public bool isProgrammaticallyPopulated; } }
class ToolParameterMenu {
    public enum ToggleState { On,Off }
    public class ToggleData {
        public string name;
        public bool IsOn;
        public ToggleData(string n,ToggleState state,bool inclusive){name=n; IsOn=state==ToggleState.On;}
    }
}
class GameScreenManager {
    public static GameScreenManager Instance=new();
    public GameObject ssOverlayCanvas=new(){transform=new()};
}
class ClusterManager {
    public static ClusterManager Instance=new();
    public int activeWorldId=>0;
}
class Game {
    public static Game Instance=new();
    public static Camera MainCamera=new();
    public CircuitManager circuitManager=new();
    public Game electricalConduitSystem=>this;
    public ElectricalUtilityNetwork GetNetworkByID(ushort id)=>null;
}
class World {}
class GridVisibleArea {
    public static int scans;
    public static (Vector2I Min,Vector2I Max) GetVisibleArea() {
        scans++; return (new(0,0),new(255,255));
    }
}
record struct Vector2I(int x,int y);
static class Grid {
    public static int WidthInCells=256, HeightInCells=256;
    public static byte[] Visible=new byte[65536],WorldIdx=new byte[65536];
    public static float[] Mass=new float[65536];
    public static Element[] Element=new Element[65536];
    public enum SceneLayer { Ore }
    public static Vector3 CellToPosCCC(int c,SceneLayer layer)=>new(c,42);
    public static int PosToCell(GameObject o)=>0;
    public static bool IsValidCell(int cell)=>cell>=0 && cell<65536;
}
class Element { public bool IsGas=true; }
class SelectTool {
    public static SelectTool Instance=new();
    public KSelectable selected;
    public void SelectAndFocus(Vector3 pos,KSelectable target){}
}
class KSelectable:Component {}
enum ConduitType { Gas,Liquid }
class ElementFilter:Component {
    public ElementFilter portInfo=>this;
    public ConduitType conduitType=>ConduitType.Gas;
    public int GetFilteredCell()=>3;
}
class Building:Component { public int GetUtilityOutputCell()=>4; }
record struct Tag(string name) {
    public bool IsValid=>name!=null;
    public string ProperName()=>name;
}
static class GameTags { public static Tag Void=>default; }
class Filterable:Component { public Tag SelectedTag=new("Oxygen"); }
static class STRINGS {
    public static class UI {
        public static string StripLinkFormatting(string s)=>s;
        public static string StripStyleFormatting(string s)=>s;
    }
}
class CircuitManager {
    public const ushort INVALID_ID=65535;
    public ushort GetCircuitID(WireUtilityNetworkLink link)=>0;
    public List<CircuitInfo> circuitInfo=new();
    public class CircuitInfo { public List<WireUtilityNetworkLink>[] bridgeGroups=new List<WireUtilityNetworkLink>[0]; }
}
class ElectricalUtilityNetwork {
    public ushort id=>0;
    public List<Wire>[] wireGroups=new List<Wire>[0];
}
class Wire:Component {
    public ushort NetworkID=>0;
    public enum WattageRating { Low,High }
    public static float GetMaxWattageAsFloat(WattageRating r)=>1000;
}
class WireUtilityNetworkLink:Component { public bool IsVirtual=>false; }
class UserMenu {}
class UserMenuScreen {
    public void AddButtons(KIconButtonMenu.ButtonInfo[] info)=>throw new Exception("Unexpected wire button");
}
class KIconButtonMenu {
    public class ButtonInfo { public ButtonInfo(string icon,string label,Action click,string tooltipText){} }
}
