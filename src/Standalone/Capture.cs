using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NewEffects {
    // Own one instance per world. Call on the main thread, with the world
    // camera, after liquid textures are ready and before the world is drawn.
    // The returned target is borrowed until the next capture or Dispose.
    public sealed class WaterSignal : IDisposable {
        GameObject cameraObject, meshObject;
        Camera camera;
        MeshFilter filter;
        MeshRenderer draw;
        readonly RenderTexture[] targets=new RenderTexture[2];
        RenderTexture modern;
        // Keep at most one screen set briefly while panning across a boundary.
        // At 4K the pair alone exceeds this budget and is released immediately.
        const long IdleLimit=112L*1024*1024;
        const float GraceSeconds=.25f;
        float idleSince=-1f, modernSince=-1f;
        Texture2D flags, neutral;
        MaterialPropertyBlock properties;
        int layer;
        bool disposed, warned;
        [ThreadStatic] static bool capturing;

        static int ChooseLayer() {
            int used = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (go != null) used |= 1 << go.layer;
            // Prefer a slot with no project layer name, even when the named
            // slots have no renderer in this particular colony.
            int fallback = -1;
            for (int i = 30; i >= 8; i--) {
                if ((used & (1 << i)) != 0) continue;
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
                if (fallback < 0) fallback = i;
            }
            if (fallback >= 0) return fallback;
            throw new InvalidOperationException("No empty layer for the water camera");
        }

        void PrepareObjects(MeshRenderer parent, Mesh source) {
            if (camera == null) {
                if (cameraObject != null) Object.Destroy(cameraObject);
                cameraObject = new GameObject("Water signal camera");
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
            }
            if (draw == null || filter == null) {
                if (meshObject != null) Object.Destroy(meshObject);
                layer = ChooseLayer();
                meshObject = new GameObject("Water signal surface");
                meshObject.layer = layer;
                filter = meshObject.AddComponent<MeshFilter>();
                draw = meshObject.AddComponent<MeshRenderer>();
                draw.enabled = false;
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.lightProbeUsage = LightProbeUsage.Off;
                draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            if (meshObject.transform.parent != parent.transform) {
                meshObject.transform.SetParent(parent.transform, false);
                meshObject.transform.localPosition = Vector3.zero;
                meshObject.transform.localRotation = Quaternion.identity;
                meshObject.transform.localScale = Vector3.one;
            }
            if (meshObject.layer != layer) meshObject.layer = layer;
            if (filter.sharedMesh != source) filter.sharedMesh = source;
            if (draw.sharedMaterial != parent.sharedMaterial)
                draw.sharedMaterial = parent.sharedMaterial;
        }

        void PrepareTargets(int width, int height, Texture liquid,int index) {
            var signal=index==2?modern:targets[index];
            if (signal == null || signal.width != width || signal.height != height) {
                ReleaseTarget(index);
                var format=index==0?RenderTextureFormat.ARGBFloat:index==1?RenderTextureFormat.RGFloat:RenderTextureFormat.ARGB32;
                signal = new RenderTexture(width, height, 0, format);
                if(index==2)modern=signal;
                else targets[index]=signal;
                signal.filterMode = FilterMode.Point;
                signal.wrapMode = TextureWrapMode.Clamp;
            }
            if (!signal.IsCreated() && !signal.Create())
                throw new InvalidOperationException("Cannot create floating-point water buffer");
            if (flags == null || neutral == null || flags.width != liquid.width || flags.height != liquid.height) {
                var next = new Texture2D(liquid.width, liquid.height, TextureFormat.RGBA32, false);
                try {
                    next.filterMode = FilterMode.Point;
                    next.wrapMode = liquid.wrapMode;
                    var values = next.GetRawTextureData<Color32>();
                    var water = new Color32(2, 0, 0, 0);
                    for (int i = 0; i < values.Length; i++) values[i] = water;
                    // Both textures are constants. No CPU readback or edits after upload.
                    next.Apply(false, true);
                    if(neutral!=null)Object.Destroy(neutral);
                    neutral=new Texture2D(liquid.width,liquid.height,TextureFormat.RGBA32,false);
                    neutral.filterMode=FilterMode.Point;
                    neutral.wrapMode=liquid.wrapMode;
                    values = neutral.GetRawTextureData<Color32>();
                    for (int i = 0; i < values.Length; i++) values[i] = new Color32(0,0,0,128);
                    neutral.Apply(false,true);
                } catch {
                    Object.Destroy(next);
                    throw;
                }
                if (flags != null) Object.Destroy(flags);
                flags = next;
            }
        }

        public RenderTexture Capture(Camera main, Mesh source, MeshRenderer parent, Texture correctedLiquid,int index,Texture styles=null) {
            if (disposed || capturing || main == null || main == camera || source == null ||
                parent == null || parent.sharedMaterial == null || !parent.gameObject.activeInHierarchy ||
                correctedLiquid == null || correctedLiquid.width < 1 || correctedLiquid.height < 1)
                return null;
            int width = Screen.width, height = Screen.height;
            if (width < 1 || height < 1) return null;
            var previous = RenderTexture.active;
            bool previousSRGB = GL.sRGBWrite;
            bool rendered=false;
            capturing = true;
            try {
                PrepareObjects(parent, source);
                PrepareTargets(width, height, correctedLiquid,index);
                var signal=index==2?modern:targets[index];
                camera.CopyFrom(main);
                camera.enabled = false;
                camera.transform.position = main.transform.position;
                camera.transform.rotation = main.transform.rotation;
                camera.targetTexture = signal;
                camera.cullingMask = 1 << meshObject.layer;
                camera.backgroundColor = Color.clear;
                camera.clearFlags = CameraClearFlags.SolidColor;
                if (properties == null) properties = new MaterialPropertyBlock();
                properties.Clear();
                parent.GetPropertyBlock(properties);
                properties.SetTexture(WaterProperty.LiquidTex, correctedLiquid);
                properties.SetTexture(WaterProperty.MaterialDataTex, index==2?styles:flags);
                if(index!=2) {
                    // The composite handles cooling once. The modern side of
                    // a contact keeps its actual heat, opacity and material.
                    properties.SetTexture(WaterProperty.LiquidDataTex, neutral);
                    properties.SetFloat(WaterProperty.Opacity, 1f);
                    properties.SetFloat(WaterProperty.OpaqueLiquidsOpacity, 1f);
                }
                properties.SetFloat(WaterProperty.DistortionStrength, 0f);
                properties.SetTexture(WaterProperty.MRT0, Texture2D.blackTexture);
                properties.SetTexture(WaterProperty.MRT1, Texture2D.blackTexture);
                draw.SetPropertyBlock(properties);
                draw.enabled = true;
                camera.Render();
                rendered=true;
                warned = false;
                return signal;
            } catch (Exception e) {
                if (!warned) UnityEngine.Debug.LogWarning("[WaterSignal] " + e);
                warned = true;
                return null;
            } finally {
                try {
                    try {
                        if (draw != null) draw.enabled = false;
                    } finally {
                        if (camera != null) {
                            try { camera.enabled = false; }
                            finally { camera.targetTexture = null; }
                        }
                    }
                } finally {
                    try {
                        // Moono's Camera.Render normally restores this binding.
                        // Setting it again rebinds the GPU target and viewport.
                        // Force restoration on failures and changed references.
                        try {
                            if (!rendered || !ReferenceEquals(RenderTexture.active,previous))
                                RenderTexture.active = previous;
                        } finally { GL.sRGBWrite = previousSRGB; }
                    } finally { capturing = false; }
                }
            }
        }

        internal void TrimTargets(bool visible,bool mixed) {
            var first=targets[0];
            if(first==null) {
                if(targets[1]!=null || modern!=null)ReleaseTargets();
                return;
            }
            int width=Screen.width,height=Screen.height;
            if(first.width!=width || first.height!=height) {
                ReleaseTargets();
                return;
            }
            float now=Time.unscaledTime;
            long pixels=(long)width*height;
            if(visible)idleSince=-1f;
            else {
                if(idleSince<0f)idleSince=now;
                if(pixels*24>IdleLimit || now-idleSince>=GraceSeconds) {
                    ReleaseTargets();
                    return;
                }
            }
            if(mixed || modern==null)modernSince=-1f;
            else {
                if(modernSince<0f)modernSince=now;
                if(pixels*(visible?4:28)>IdleLimit || now-modernSince>=GraceSeconds)ReleaseTarget(2);
            }
        }
        void ReleaseTargets() {
            ReleaseTarget(0); ReleaseTarget(1); ReleaseTarget(2);
            idleSince=modernSince=-1f;
        }
        void ReleaseTarget(int index) {
            var signal=index==2?modern:targets[index];
            if (signal == null) return;
            signal.Release();
            Object.Destroy(signal);
            if(index==2)modern=null;
            else targets[index]=null;
        }

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            if (draw != null) draw.enabled = false;
            if (camera != null) { camera.enabled = false; camera.targetTexture = null; }
            if (meshObject != null) Object.Destroy(meshObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
            if (flags != null) Object.Destroy(flags);
            if (neutral != null) Object.Destroy(neutral);
            ReleaseTargets();
            properties = null;
        }
    }
}
