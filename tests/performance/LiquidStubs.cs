// CPU-only doubles for the API surface used by Capture, Signals and Regions.
// Count renders, retain real mesh data, and simulate two alternating 8-bit maps.
// No screen pixels are synthesized or compared by this test.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.Rendering {
    public enum ShadowCastingMode { Off }
    public enum LightProbeUsage { Off }
    public enum ReflectionProbeUsage { Off }
    public enum IndexFormat { UInt32 }
}
namespace UnityEngine {
    public enum HideFlags { HideAndDontSave }
    public enum FilterMode { Bilinear, Point }
    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Clamp }
    public enum RenderTextureFormat { ARGBFloat, RGFloat, ARGB32 }
    public enum CameraClearFlags { SolidColor }
    public enum FindObjectsInactive { Include }
    public enum FindObjectsSortMode { None }
    public class Object {
        public string name;
        public HideFlags hideFlags;
        public int GetInstanceID() {return GetHashCode();}
        public static void Destroy(Object o) { }
        public static T[] FindObjectsByType<T>(FindObjectsInactive a,FindObjectsSortMode b) {return new T[0];}
    }
    public static class LayerMask { public static string LayerToName(int index) {return "";} }
    public static class Screen { public static int width=1920,height=1080; }
    public static class Time { public static float unscaledTime; }
    public static class GL { public static bool sRGBWrite; }
    public static class Debug {
        public static int simulatedWarnings;
        public static void LogWarning(string text) {
            if(text.Contains("simulated render failure"))simulatedWarnings++;
            else throw new Exception(text);
        }
    }
    public struct Vector2 { public float x,y; public Vector2(float a,float b) {x=a;y=b;} }
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float a,float b,float c) {x=a;y=b;z=c;}
        public static Vector3 zero,one,back;
    }
    public struct Vector4 { public Vector4(float a,float b,float c,float d) {} }
    public struct Quaternion { public static Quaternion identity; }
    public struct Color {public static Color clear;}
    public struct Color32 {
        public byte r,g,b,a;
        public Color32(byte x,byte y,byte z,byte w) {r=x;g=y;b=z;a=w;}
    }
    public class Transform {
        public Transform parent;
        public Vector3 localPosition,position,localScale;
        public Quaternion rotation,localRotation;
        public void SetParent(Transform p,bool preserve) {parent=p;}
    }
    public class GameObject : Object {
        public int layer;
        public bool activeInHierarchy=true;
        public Transform transform=new Transform();
        readonly Dictionary<Type,Component> components=new Dictionary<Type,Component>();
        public GameObject(string label) {name=label;}
        public T AddComponent<T>() where T:Component,new() {
            var c=new T{gameObject=this};
            components[typeof(T)]=c;
            return c;
        }
        public T Get<T>() where T:Component {return (T)components[typeof(T)];}
    }
    public class Component : Object {
        public GameObject gameObject;
        public bool enabled;
        public Transform transform {get{return gameObject.transform;}}
        public T GetComponent<T>() where T:Component {return gameObject.Get<T>();}
    }
    public class MeshFilter : Component {public Mesh sharedMesh;}
    public class MeshRenderer : Component {
        public Material sharedMaterial;
        public Rendering.ShadowCastingMode shadowCastingMode;
        public Rendering.LightProbeUsage lightProbeUsage;
        public Rendering.ReflectionProbeUsage reflectionProbeUsage;
        public bool receiveShadows;
        public void GetPropertyBlock(MaterialPropertyBlock m) {}
        public void SetPropertyBlock(MaterialPropertyBlock m) {}
    }
    public class Mesh : Object {
        public Vector3[] vertices;
        public Vector2[] uv;
        public int[] triangles;
        public int subMeshCount=1,bounds;
        public Rendering.IndexFormat indexFormat;
        public void MarkDynamic() {}
        public void Clear() {}
        public void SetVertices(List<Vector3> v) {vertices=v.ToArray();}
        public void SetUVs(int which,List<Vector2> v) {uv=v.ToArray();}
        public void SetNormals(List<Vector3> v) {}
        public void SetTangents(List<Vector4> v) {}
        public void SetTriangles(List<int> t,int i,bool b) {triangles=t.ToArray();}
    }
    public class Texture : Object {
        public int width,height;
        public FilterMode filterMode;
        public TextureWrapMode wrapMode;
    }
    public class Texture2D : Texture {
        public TextureFormat format;
        public int mipmapCount=1,uploads;
        public bool isReadable=true;
        public Color32[] pixels;
        public static Texture2D blackTexture=new Texture2D(1,1,TextureFormat.RGBA32,false);
        public Texture2D(int w,int h,TextureFormat f,bool mip,bool linear=false) {
            width=w;height=h;format=f;pixels=new Color32[w*h];
        }
        public T[] GetRawTextureData<T>() {
            if(!isReadable)throw new InvalidOperationException("read after discard");
            return (T[])(object)pixels;
        }
        public void SetPixels32(Color32[] p) {p.CopyTo(pixels,0);}
        public void Apply(bool mip,bool discard) {uploads++;isReadable=!discard;}
    }
    public class RenderTexture : Texture {
        static RenderTexture current;
        public static int writes;
        public static bool throwOnBind;
        public static RenderTexture active {
            get {return current;}
            set {
                writes++;
                current=value;
                if(throwOnBind)throw new InvalidOperationException("simulated binding failure");
            }
        }
        public static int allocated,released;
        public bool created;
        public RenderTextureFormat format;
        public Color32[] pixels;
        public RenderTexture(int w,int h,int depth,RenderTextureFormat f) {width=w;height=h;format=f;}
        public bool Create() {allocated++;return created=true;}
        public bool IsCreated() {return created;}
        public void Release() {if(created)released++;created=false;}
    }
    public class Shader : Object {
        public static Texture state=Texture2D.blackTexture;
        public static int lookups;
        static readonly List<string> names=new List<string>();
        public static int PropertyToID(string name) {
            lookups++;
            int id=names.IndexOf(name);
            if(id>=0)return id;
            names.Add(name);
            return names.Count-1;
        }
        public static string NameOf(int id) {return names[id];}
        public static Texture GetGlobalTexture(string name) {return GetGlobalTexture(PropertyToID(name));}
        public static Texture GetGlobalTexture(int id) {
            if(NameOf(id)!="_LiquidDataTex")throw new Exception("wrong state texture");
            return state;
        }
    }
    public class Material : Object {
        public Shader shader=new Shader{name="Klei/LerpEffect"};
        public Dictionary<string,Texture> textures=new Dictionary<string,Texture>();
        public float amount;
        public float GetFloat(string key) {return GetFloat(Shader.PropertyToID(key));}
        public void SetFloat(string key,float value) {SetFloat(Shader.PropertyToID(key),value);}
        public void SetTexture(string key,Texture value) {SetTexture(Shader.PropertyToID(key),value);}
        public float GetFloat(int id) {return amount;}
        public void SetFloat(int id,float value) {if(Shader.NameOf(id)=="_Lerp")amount=value;}
        public void SetTexture(int id,Texture value) {textures[Shader.NameOf(id)]=value;}
    }
    public class MaterialPropertyBlock : Material {public void Clear() {textures.Clear();}}
    public class Camera : Component {
        public static Camera main=new GameObject("main").AddComponent<Camera>();
        public static int mapDraws,screenDraws;
        public static Action onCapture;
        public Color backgroundColor;
        public CameraClearFlags clearFlags;
        public int cullingMask;
        public RenderTexture targetTexture;
        public Action renderMap;
        public void CopyFrom(Camera from) {}
        public void Render() {
            if(renderMap==null) {
                screenDraws++;
                if(onCapture!=null)onCapture();
            }
            else {mapDraws++;renderMap();}
        }
    }
}

public enum SimHashes { Air,Classic,Modern,Metal,OtherClassic }
public class Substance {public Color32 colour; public bool IsOpaqueLiquid;}
public class Element {
    public bool IsLiquid;
    public ushort idx;
    public SimHashes id;
    public Substance substance;
}
public static class ElementLoader {public static Element[] elements=new Element[5];}
public static class Grid {
    public const int WidthInCells=23,HeightInCells=17;
    public sealed class Indexer {
        readonly ushort[] indices=new ushort[WidthInCells*HeightInCells];
        public int reads;
        public ushort this[int i] {
            get {reads++;return indices[i];} set {indices[i]=value;}
        }
    }
    public static readonly Indexer ElementIdx=new Indexer();
    public static Element[] Element=new Element[WidthInCells*HeightInCells];
}
public static class GridVisibleArea {
    public struct Point {public int x,y;}
    public struct Bounds {public Point Min,Max;}
    public static Bounds area;
    public static Bounds GetVisibleArea() {return area;}
}
public class CameraController {public static CameraController Instance=new CameraController();}
public class WaterCubes {
    public MeshRenderer waterRenderer;
    public Material material;
    public WaterCubes() {
        var go=new GameObject("original");
        waterRenderer=go.AddComponent<MeshRenderer>();
        waterRenderer.enabled=true;
        waterRenderer.sharedMaterial=material=new Material();
        material.shader.name="Klei/Liquid";
        int w=Grid.WidthInCells,h=Grid.HeightInCells;
        go.AddComponent<MeshFilter>().sharedMesh=new Mesh {
            vertices=new[]{Vector3.zero,new Vector3(w,0,0),new Vector3(0,h,0),new Vector3(w,h,0)},
            triangles=new[]{0,1,2,2,1,3}, uv=new Vector2[0]
        };
    }
}
public class PropertyTextures {
    public enum Property {Liquid,MaterialData}
    public static PropertyTextures instance=new PropertyTextures();
    public TextureLerper[] lerpers=new TextureLerper[1];
    readonly Texture2D[] externallyUpdatedTextures=new Texture2D[2];
    public Texture2D this[int i] {get{return externallyUpdatedTextures[i];}}
    public PropertyTextures() {
        for(int i=0;i<2;i++) externallyUpdatedTextures[i]=new Texture2D(Grid.WidthInCells,Grid.HeightInCells,TextureFormat.RGBA32,false);
        lerpers[0]=new TextureLerper(this[0],"native",FilterMode.Point,TextureFormat.RGBA32);
    }
}
public class TextureLerper {
    public static int updates;
    readonly Material Material=new Material();
    readonly Camera textureCam=new GameObject("map").AddComponent<Camera>();
    readonly RenderTexture[] BlendTextures=new RenderTexture[2];
    int which;
    public void SetAmount(float a) {Material.amount=a;}
    public TextureLerper(Texture2D source,string name,FilterMode f,TextureFormat format) {
        for(int i=0;i<2;i++) BlendTextures[i]=new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32)
            {pixels=new Color32[source.pixels.Length]};
        textureCam.renderMap=delegate {
            var old=BlendTextures[1-which].pixels;
            var dst=BlendTextures[which];
            dst.created=true;
            for(int i=0;i<old.Length;i++) {
                var a=old[i];var b=source.pixels[i];
                dst.pixels[i]=new Color32(Mix(a.r,b.r),Mix(a.g,b.g),Mix(a.b,b.b),Mix(a.a,b.a));
            }
        };
    }
    byte Mix(byte from,byte to) {return (byte)Math.Round(from+(to-from)*Material.amount);}
    public Texture Update() {updates++;which=1-which;return textureCam.targetTexture=BlendTextures[which];}
}
